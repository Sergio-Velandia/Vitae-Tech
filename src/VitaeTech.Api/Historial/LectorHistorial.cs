using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Historial;

/// <summary>
/// Lee la línea de vida de un equipo y el detalle de sus servicios. Sirve igual a los dos roles: ninguna consulta toca la
/// parte interna (RNF-02) y el aislamiento lo ponen los filtros globales.
/// <para>
/// Las etapas y los cambios se muestran en su versión vigente: el registro original nunca cambia, así que encima se
/// aplican, en orden, las versiones nuevas de sus correcciones (RF-13). Las fechas de los eventos y el orden de la línea
/// de vida usan la fecha vigente (<see cref="VitaeDbContext.FechaVigente"/>).
/// </para>
/// </summary>
public sealed class LectorHistorial(VitaeDbContext db)
{
    /// <summary>Una página de la línea de vida, en el orden pedido.</summary>
    public async Task<ListaPaginada<EventoHistorialDto>> HistorialAsync(Guid equipoId, OrdenHistorial orden, Paginacion paginacion,
        CancellationToken ct)
    {
        var pagina = await Filas(Ordenados(equipoId, await PiezasMovidasAsync(equipoId, ct), orden)).PaginarAsync(paginacion, ct);
        return new ListaPaginada<EventoHistorialDto>(await DetallarAsync(pagina.Elementos, ct), pagina.Pagina, pagina.Tamano, pagina.Total);
    }

    /// <summary>La línea de vida completa, sin páginas y del más antiguo al más reciente, para el PDF del historial.</summary>
    public async Task<List<EventoHistorialDto>> LineaDeVidaAsync(Guid equipoId, CancellationToken ct) =>
        await DetallarAsync(await Filas(Ordenados(equipoId, await PiezasMovidasAsync(equipoId, ct), OrdenHistorial.Cronologico)).ToListAsync(ct), ct);

    /// <summary>
    /// Los cambios hechos en otros equipos que movieron una pieza desde este o hacia este: quedan en los dos historiales.
    /// Van en una consulta aparte para que la línea de vida siga usando el índice de sus eventos.
    /// </summary>
    private Task<List<Guid>> PiezasMovidasAsync(Guid equipoId, CancellationToken ct) =>
        db.CambiosComponente.AsNoTracking()
            .Where(c => c.EquipoOrigenId == equipoId || c.EquipoDestinoId == equipoId)
            .Select(c => c.EventoId)
            .ToListAsync(ct);

    /// <summary>
    /// Por la fecha vigente (puede estar corregida). A la misma hora (el alta o la confirmación abren un servicio en el mismo
    /// instante) manda el orden lógico. Un orden es exactamente el otro al revés.
    /// </summary>
    private IQueryable<Evento> Ordenados(Guid equipoId, List<Guid> piezasMovidas, OrdenHistorial orden)
    {
        Expression<Func<Evento, int>> lugar = e => e.Tipo == TipoEvento.Alta ? 0
            : e.Tipo == TipoEvento.Confirmacion || e.Tipo == TipoEvento.Rechazo ? 1
            : e.Tipo == TipoEvento.Servicio ? 2
            : e.Tipo == TipoEvento.CambioComponente ? 3
            : e.Tipo == TipoEvento.Correccion ? 4
            : 5;
        var eventos = db.Eventos.AsNoTracking().Where(e => e.EquipoId == equipoId || piezasMovidas.Contains(e.Id));
        return orden == OrdenHistorial.Reciente
            ? eventos.OrderByDescending(e => VitaeDbContext.FechaVigente(e.Id)).ThenByDescending(lugar).ThenByDescending(e => e.Id)
            : eventos.OrderBy(e => VitaeDbContext.FechaVigente(e.Id)).ThenBy(lugar).ThenBy(e => e.Id);
    }

    /// <summary>Un evento con su detalle, o null si no existe o no es visible.</summary>
    public async Task<EventoHistorialDto?> EventoAsync(Guid id, CancellationToken ct)
    {
        var filas = await Filas(db.Eventos.AsNoTracking().Where(e => e.Id == id)).ToListAsync(ct);
        return (await DetallarAsync(filas, ct)).SingleOrDefault();
    }

    /// <summary>Un servicio con sus etapas y cambios en su versión vigente, o null si no existe o no es visible.</summary>
    public async Task<ServicioDto?> ServicioAsync(Guid id, CancellationToken ct) =>
        (await ServiciosAsync(db.Servicios.Where(s => s.EventoId == id), ct)).GetValueOrDefault(id);

    /// <summary>Un cambio de componente en su versión vigente, o null si no existe o no es visible.</summary>
    public async Task<CambioDto?> CambioAsync(Guid id, CancellationToken ct) =>
        (await CambiosAsync(db.CambiosComponente.Where(c => c.EventoId == id), ct)).SingleOrDefault();

    private IQueryable<FilaEvento> Filas(IQueryable<Evento> eventos) =>
        eventos.Select(e => new FilaEvento
        {
            Id = e.Id,
            Tipo = e.Tipo,
            Fecha = VitaeDbContext.FechaVigente(e.Id),
            AutorId = e.AutorId,
            AutorNombre = db.Usuarios.Where(u => u.Id == e.AutorId).Select(u => u.Nombre).First(),
            RolAutor = e.RolAutor,
            Motivo = e is EventoBaja ? ((EventoBaja)e).Motivo : e is EventoRechazo ? ((EventoRechazo)e).Motivo : null,
            VersionAnterior = e is EventoConfirmacion ? ((EventoConfirmacion)e).VersionAnterior : null,
            QueLePasa = e is EventoAlta ? ((EventoAlta)e).QueLePasa : null,
        });

    /// <summary>El detalle de los eventos dados, con una consulta por tipo.</summary>
    private async Task<List<EventoHistorialDto>> DetallarAsync(IReadOnlyList<FilaEvento> filas, CancellationToken ct)
    {
        var ids = filas.Select(e => e.Id).ToList();
        var servicios = await ServiciosAsync(db.Servicios.Where(s => ids.Contains(s.EventoId)), ct);
        var cambios = (await CambiosAsync(db.CambiosComponente.Where(c => ids.Contains(c.EventoId)), ct)).ToDictionary(c => c.Id);
        var correcciones = await db.Correcciones.AsNoTracking()
            .Where(c => ids.Contains(c.EventoId))
            .Select(c => new
            {
                c.EventoId,
                c.Objetivo,
                c.EventoCorregidoId,
                c.Motivo,
                c.VersionAnterior,
                c.VersionNueva,
                DatosPersonales = c.DatosPersonales.OrderBy(d => d.Campo)
                    .Select(d => new DatoPersonalCorregidoDto(d.Campo, d.ValorAnterior, d.ValorNuevo)).ToList(),
            })
            .ToDictionaryAsync(c => c.EventoId, ct);

        return filas.Select(e => new EventoHistorialDto(
            e.Id, e.Tipo, e.Fecha, e.AutorId, e.AutorNombre, e.RolAutor, e.Motivo, Json(e.VersionAnterior),
            servicios.GetValueOrDefault(e.Id),
            cambios.GetValueOrDefault(e.Id),
            correcciones.TryGetValue(e.Id, out var c)
                ? new CorreccionDto(c.Objetivo, c.EventoCorregidoId, c.Motivo, Json(c.VersionAnterior)!.Value,
                    Json(c.VersionNueva)!.Value, c.DatosPersonales)
                : null)
        { QueLePasa = e.QueLePasa }).ToList();
    }

    private async Task<Dictionary<Guid, ServicioDto>> ServiciosAsync(IQueryable<Servicio> consulta, CancellationToken ct)
    {
        var filas = await consulta.AsNoTracking()
            .Select(s => new
            {
                s.EventoId,
                s.Evento.EquipoId,
                s.NumeroOrden,
                Fecha = VitaeDbContext.FechaVigente(s.EventoId),
                s.Evento.AutorId,
                AutorNombre = db.Usuarios.Where(u => u.Id == s.Evento.AutorId).Select(u => u.Nombre).First(),
                s.LoQueBuscaCliente,
                Etapas = s.Etapas.Select(e => new EtapaDto(
                    e.Etapa, e.Fecha, e.AutorId, db.Usuarios.Where(u => u.Id == e.AutorId).Select(u => u.Nombre).First(),
                    e.Diagnostico, e.SolucionPropuesta, e.LoQueSeHizo, e.Motivo, e.Observacion, false)).ToList(),
                // Solo los datos del adjunto, nunca su contenido.
                Evidencias = s.Evidencias.OrderBy(e => e.Fecha).ThenBy(e => e.Id).Select(e => new EvidenciaDto(
                    e.Id, e.Tipo, e.Descripcion, e.Adjunto.TipoContenido, e.Adjunto.TamanoOriginal, e.Fecha, e.AutorId,
                    db.Usuarios.Where(u => u.Id == e.AutorId).Select(u => u.Nombre).First())).ToList(),
            })
            .ToListAsync(ct);

        var ids = filas.Select(f => f.EventoId).ToList();
        var cambios = (await CambiosAsync(db.CambiosComponente.Where(c => ids.Contains(c.ServicioId)), ct)).ToLookup(c => c.ServicioId);
        var correcciones = await VersionesNuevasAsync(ids, ct);

        return filas.ToDictionary(f => f.EventoId, f =>
        {
            // Las etapas se ordenan por su lugar en el servicio, no por texto ni por fecha (pueden compartir fecha).
            var etapas = f.Etapas.OrderBy(e => e.Etapa).ToList();
            var loQueBusca = f.LoQueBuscaCliente;
            foreach (var nueva in correcciones[f.EventoId])
            {
                var etapa = VersionVigente.EtapaCorregida(nueva);
                var indice = etapas.FindIndex(e => e.Etapa == etapa);
                if (indice >= 0)
                {
                    etapas[indice] = VersionVigente.Aplicar(etapas[indice], nueva);
                    loQueBusca = VersionVigente.Texto(nueva, VersionVigente.LoQueBuscaCliente, loQueBusca)!;
                }
            }

            var actual = etapas[^1].Etapa;
            return new ServicioDto(f.EventoId, f.EquipoId, f.NumeroOrden, f.Fecha, f.AutorId, f.AutorNombre, loQueBusca,
                actual, actual == Etapa.Entrega, etapas, [.. cambios[f.EventoId]], f.Evidencias);
        });
    }

    private async Task<List<CambioDto>> CambiosAsync(IQueryable<CambioComponente> consulta, CancellationToken ct)
    {
        var cambios = await consulta.AsNoTracking()
            .OrderBy(c => c.Evento.Fecha).ThenBy(c => c.EventoId)
            .Select(c => new CambioDto(
                c.EventoId, c.Evento.Equipo.CodigoQr, c.ServicioId, c.Servicio.NumeroOrden, c.Clase, c.Componente, c.Antes, c.Despues, c.CampoFicha,
                c.EquipoOrigenId, db.Equipos.Where(e => e.Id == c.EquipoOrigenId).Select(e => e.CodigoQr).FirstOrDefault(),
                c.EquipoDestinoId, db.Equipos.Where(e => e.Id == c.EquipoDestinoId).Select(e => e.CodigoQr).FirstOrDefault(),
                false))
            .ToListAsync(ct);

        var correcciones = await VersionesNuevasAsync(cambios.Select(c => c.Id).ToList(), ct);
        return cambios.Select(c => correcciones[c.Id].Aggregate(c, VersionVigente.Aplicar)).ToList();
    }

    /// <summary>Las versiones nuevas de las correcciones de esos eventos, en el orden en que se hicieron.</summary>
    private async Task<ILookup<Guid, JsonElement>> VersionesNuevasAsync(List<Guid> corregidos, CancellationToken ct)
    {
        if (corregidos.Count == 0)
        {
            return Array.Empty<JsonElement>().ToLookup(_ => Guid.Empty);
        }

        var filas = await db.Correcciones.AsNoTracking()
            .Where(c => c.EventoCorregidoId != null && corregidos.Contains(c.EventoCorregidoId.Value))
            .OrderBy(c => c.Evento.Fecha).ThenBy(c => c.EventoId)
            .Select(c => new { Corregido = c.EventoCorregidoId!.Value, c.VersionNueva })
            .ToListAsync(ct);
        return filas.ToLookup(f => f.Corregido, f => Json(f.VersionNueva)!.Value);
    }

    private static JsonElement? Json(string? json) => json is null ? null : JsonDocument.Parse(json).RootElement.Clone();

    /// <summary>Un evento de la línea de vida antes de agregarle su detalle.</summary>
    private sealed class FilaEvento
    {
        public Guid Id { get; init; }
        public TipoEvento Tipo { get; init; }
        public DateTimeOffset Fecha { get; init; }
        public Guid AutorId { get; init; }
        public string AutorNombre { get; init; } = null!;
        public Rol RolAutor { get; init; }
        public string? Motivo { get; init; }
        public string? VersionAnterior { get; init; }
        public string? QueLePasa { get; init; }
    }
}
