using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Historial;

/// <summary>
/// Lee la línea de vida de un equipo y el detalle de sus servicios. Sirve igual a los dos roles: ninguna consulta toca la
/// parte interna (RNF-02) y el aislamiento lo ponen los filtros globales.
/// </summary>
public sealed class LectorHistorial(VitaeDbContext db)
{
    /// <summary>Una página de la línea de vida, del evento más antiguo al más reciente.</summary>
    public async Task<ListaPaginada<EventoHistorialDto>> HistorialAsync(Guid equipoId, Paginacion paginacion, CancellationToken ct)
    {
        var pagina = await db.Eventos.AsNoTracking()
            .Where(e => e.EquipoId == equipoId)
            // A la misma hora (el alta o la confirmación abren un servicio en el mismo instante) manda el orden lógico.
            .OrderBy(e => e.Fecha)
            .ThenBy(e => e.Tipo == TipoEvento.Alta ? 0
                : e.Tipo == TipoEvento.Confirmacion || e.Tipo == TipoEvento.Rechazo ? 1
                : e.Tipo == TipoEvento.Servicio ? 2
                : e.Tipo == TipoEvento.CambioComponente ? 3
                : e.Tipo == TipoEvento.Correccion ? 4
                : 5)
            .ThenBy(e => e.Id)
            .Select(e => new
            {
                e.Id,
                e.Tipo,
                e.Fecha,
                e.AutorId,
                AutorNombre = db.Usuarios.Where(u => u.Id == e.AutorId).Select(u => u.Nombre).First(),
                e.RolAutor,
                Motivo = e is EventoBaja ? ((EventoBaja)e).Motivo : e is EventoRechazo ? ((EventoRechazo)e).Motivo : null,
                VersionAnterior = e is EventoConfirmacion ? ((EventoConfirmacion)e).VersionAnterior : null,
            })
            .PaginarAsync(paginacion, ct);

        // El detalle solo de los eventos de esta página, en una consulta por tipo.
        var ids = pagina.Elementos.Select(e => e.Id).ToList();
        var servicios = await ServiciosAsync(db.Servicios.Where(s => ids.Contains(s.EventoId)), ct);
        var cambios = (await CambiosAsync(db.CambiosComponente.Where(c => ids.Contains(c.EventoId)), ct)).ToDictionary(c => c.Id);
        var correcciones = await db.Correcciones.AsNoTracking()
            .Where(c => ids.Contains(c.EventoId))
            .Select(c => new { c.EventoId, c.Objetivo, c.EventoCorregidoId, c.Motivo, c.VersionAnterior, c.VersionNueva })
            .ToDictionaryAsync(c => c.EventoId, ct);

        var elementos = pagina.Elementos.Select(e => new EventoHistorialDto(
            e.Id, e.Tipo, e.Fecha, e.AutorId, e.AutorNombre, e.RolAutor, e.Motivo, Json(e.VersionAnterior),
            servicios.GetValueOrDefault(e.Id),
            cambios.GetValueOrDefault(e.Id),
            correcciones.TryGetValue(e.Id, out var c)
                ? new CorreccionDto(c.Objetivo, c.EventoCorregidoId, c.Motivo, Json(c.VersionAnterior)!.Value, Json(c.VersionNueva)!.Value)
                : null)).ToList();

        return new ListaPaginada<EventoHistorialDto>(elementos, pagina.Pagina, pagina.Tamano, pagina.Total);
    }

    /// <summary>Un servicio con sus etapas y cambios, o null si no existe o no es visible.</summary>
    public async Task<ServicioDto?> ServicioAsync(Guid id, CancellationToken ct) =>
        (await ServiciosAsync(db.Servicios.Where(s => s.EventoId == id), ct)).GetValueOrDefault(id);

    private async Task<Dictionary<Guid, ServicioDto>> ServiciosAsync(IQueryable<Servicio> consulta, CancellationToken ct)
    {
        var filas = await consulta.AsNoTracking()
            .Select(s => new
            {
                s.EventoId,
                s.Evento.EquipoId,
                s.NumeroOrden,
                s.Evento.Fecha,
                s.Evento.AutorId,
                AutorNombre = db.Usuarios.Where(u => u.Id == s.Evento.AutorId).Select(u => u.Nombre).First(),
                s.LoQueBuscaCliente,
                Etapas = s.Etapas.Select(e => new EtapaDto(
                    e.Etapa, e.Fecha, e.AutorId, db.Usuarios.Where(u => u.Id == e.AutorId).Select(u => u.Nombre).First(),
                    e.Diagnostico, e.SolucionPropuesta, e.LoQueSeHizo, e.Motivo, e.Observacion)).ToList(),
            })
            .ToListAsync(ct);

        var ids = filas.Select(f => f.EventoId).ToList();
        var cambios = (await CambiosAsync(db.CambiosComponente.Where(c => ids.Contains(c.ServicioId)), ct)).ToLookup(c => c.ServicioId);

        return filas.ToDictionary(f => f.EventoId, f =>
        {
            // Las etapas se ordenan por su lugar en el servicio, no por texto ni por fecha (pueden compartir fecha).
            var etapas = f.Etapas.OrderBy(e => e.Etapa).ToList();
            var actual = etapas[^1].Etapa;
            return new ServicioDto(f.EventoId, f.EquipoId, f.NumeroOrden, f.Fecha, f.AutorId, f.AutorNombre, f.LoQueBuscaCliente,
                actual, actual == Etapa.Entrega, etapas, [.. cambios[f.EventoId]]);
        });
    }

    private async Task<List<CambioDto>> CambiosAsync(IQueryable<CambioComponente> consulta, CancellationToken ct) =>
        await consulta.AsNoTracking()
            .OrderBy(c => c.Evento.Fecha).ThenBy(c => c.EventoId)
            .Select(c => new CambioDto(
                c.EventoId, c.ServicioId, c.Servicio.NumeroOrden, c.Clase, c.Componente, c.Antes, c.Despues, c.CampoFicha,
                c.EquipoOrigenId, db.Equipos.Where(e => e.Id == c.EquipoOrigenId).Select(e => e.CodigoQr).FirstOrDefault(),
                c.EquipoDestinoId, db.Equipos.Where(e => e.Id == c.EquipoDestinoId).Select(e => e.CodigoQr).FirstOrDefault()))
            .ToListAsync(ct);

    private static JsonElement? Json(string? json) => json is null ? null : JsonDocument.Parse(json).RootElement.Clone();
}
