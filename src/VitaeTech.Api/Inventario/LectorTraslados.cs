using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;

namespace VitaeTech.Api.Inventario;

/// <summary>
/// Lee lo reservado de los traslados. Solo el técnico recibe algo: el filtro global de <see cref="TrasladoReservado"/> no deja
/// ver ninguna fila a nadie más.
/// </summary>
public sealed class LectorTraslados(VitaeDbContext db)
{
    /// <summary>Los traslados de un equipo, del más reciente al más antiguo.</summary>
    public Task<List<TrasladoReservadoDto>> DelEquipoAsync(Guid equipoId, CancellationToken ct) =>
        (from t in db.TrasladosReservados.AsNoTracking()
         join e in db.Eventos on t.EventoId equals e.Id
         join origen in db.Empresas on t.EmpresaOrigenId equals origen.Id
         join destino in db.Empresas on t.EmpresaDestinoId equals destino.Id
         where e.EquipoId == equipoId
         orderby e.Fecha descending, e.Id descending
         select new TrasladoReservadoDto(e.Id, e.Fecha, origen.Id, origen.Nombre, destino.Id, destino.Nombre, t.Motivo))
        .ToListAsync(ct);

    /// <summary>Los componentes cambiados en el equipo, del más reciente al más antiguo y sin ningún texto libre.</summary>
    public Task<List<ComponenteCambiadoDto>> ComponentesCambiadosAsync(Guid equipoId, CancellationToken ct) =>
        db.CambiosComponente.AsNoTracking()
            .Where(c => c.Evento.EquipoId == equipoId)
            .OrderByDescending(c => VitaeDbContext.FechaVigente(c.EventoId)).ThenBy(c => c.EventoId)
            .Select(c => new ComponenteCambiadoDto(c.Clase, c.CampoFicha, VitaeDbContext.FechaVigente(c.EventoId)))
            .ToListAsync(ct);

    /// <summary>El equipo como era justo antes del traslado, con la empresa de entonces, y la fecha del traslado. Null si no existe.</summary>
    public async Task<(EquipoDto Equipo, DateTimeOffset Fecha)?> EquipoAntesDeAsync(Guid trasladoId, CancellationToken ct)
    {
        var fila = await (from t in db.TrasladosReservados.AsNoTracking()
                          join e in db.Eventos on t.EventoId equals e.Id
                          join origen in db.Empresas on t.EmpresaOrigenId equals origen.Id
                          where t.EventoId == trasladoId
                          select new { e.EquipoId, e.Fecha, t.EmpresaOrigenId, Empresa = origen.Nombre, t.DatosAnteriores })
            .SingleOrDefaultAsync(ct);
        if (fila is null)
        {
            return null;
        }

        var hoy = await LectorEquipos.Proyectar(db.Equipos.AsNoTracking().Where(e => e.Id == fila.EquipoId)).SingleAsync(ct);
        var antes = JsonSerializer.Deserialize<DatosGuardados>(fila.DatosAnteriores, DatosEquipo.Json)!;
        // Si esa empresa también lo había recibido, su periodo empieza ahí: el registro es de otra.
        var llegada = await db.Eventos.Where(e => e.EquipoId == fila.EquipoId && e.Tipo == TipoEvento.Traslado && e.Fecha < fila.Fecha)
            .MaxAsync(e => (DateTimeOffset?)e.Fecha, ct);
        // Solo el código VT y la fecha de registro son los de siempre; lo demás sale de lo guardado ese día.
        var equipo = new EquipoDto(hoy.Id, fila.EmpresaOrigenId, fila.Empresa, hoy.CodigoQr, antes.Identificacion.Tipo,
            antes.Identificacion.Marca, antes.Identificacion.Modelo, antes.Identificacion.Serial, antes.Identificacion.CodigoInterno,
            EstadoEquipo.Activo, llegada is null ? hoy.RegistradoEn : null, llegada ?? hoy.RegistradoEn!.Value,
            antes.Ficha is null ? null : antes.Ficha with { AsignadoA = string.Empty },
            TieneFoto: false, hoy.Version);
        return (equipo, fila.Fecha);
    }

    /// <summary>
    /// Para la orden de un servicio que se hizo cuando el equipo era de otra empresa: el equipo como era entonces. Null si el
    /// servicio es de la empresa que hoy lo tiene.
    /// </summary>
    public async Task<EquipoDto?> EquipoDelServicioAsync(ServicioDto servicio, CancellationToken ct)
    {
        var deOtra = await db.Eventos.Where(e => e.Id == servicio.Id && e.EmpresaId != e.Equipo.EmpresaId)
            .Select(e => new { e.EmpresaId, e.Fecha }).SingleOrDefaultAsync(ct);
        if (deOtra is null)
        {
            return null;
        }

        // El primer traslado en el que esa empresa entregó el equipo después de abrir el servicio.
        var salida = await (from t in db.TrasladosReservados
                            join e in db.Eventos on t.EventoId equals e.Id
                            where e.EquipoId == servicio.EquipoId && t.EmpresaOrigenId == deOtra.EmpresaId && e.Fecha >= deOtra.Fecha
                            orderby e.Fecha
                            select e.Id).FirstOrDefaultAsync(ct);
        return (await EquipoAntesDeAsync(salida, ct))?.Equipo;
    }

    /// <summary>Lo que escribe <see cref="DatosEquipo.Instantanea"/>.</summary>
    private sealed record DatosGuardados(IdentificacionGuardada Identificacion, FichaTecnicaDto? Ficha);

    private sealed record IdentificacionGuardada(TipoEquipo Tipo, string Marca, string Modelo, string? Serial, string? CodigoInterno);
}
