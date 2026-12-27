using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Privacidad;

namespace VitaeTech.Api.Inventario;

/// <summary>Arma el <see cref="EquipoDto"/> que devuelven el inventario, la revisión y los informes en PDF.</summary>
public sealed class LectorEquipos(VitaeDbContext db)
{
    /// <summary>El equipo como lo ve la API, o null si no existe o no es visible para el usuario.</summary>
    public Task<EquipoDto?> PorIdAsync(Guid id, CancellationToken ct) =>
        BuscarUnoAsync(db.Equipos.AsNoTracking().Where(e => e.Id == id), ct);

    /// <summary>
    /// Agrega a cada equipo su último servicio, con una sola consulta para todos. No va en <see cref="Proyectar"/> porque
    /// ahí PostgreSQL recorrería los servicios de todos los equipos, no solo los de la página.
    /// </summary>
    public async Task<IReadOnlyList<EquipoDto>> ConUltimoServicioAsync(IReadOnlyList<EquipoDto> equipos, CancellationToken ct)
    {
        var ids = equipos.Select(e => e.Id).ToList();
        var servicios = (await db.ResumenesServicio.AsNoTracking().Where(r => ids.Contains(r.EquipoId)).ToListAsync(ct))
            .ToLookup(r => r.EquipoId);
        return [.. equipos.Select(e => e with
        {
            // El abierto primero; si no hay, el de la última entrega.
            UltimoServicio = servicios[e.Id]
                .OrderByDescending(r => r.Entrega ?? DateTimeOffset.MaxValue).ThenByDescending(r => r.NumeroOrden)
                .Select(r => new UltimoServicioDto(r.ServicioId, r.NumeroOrden, r.Etapa, r.Entrega ?? r.Ingreso))
                .FirstOrDefault(),
        })];
    }

    public async Task<EquipoDto?> BuscarUnoAsync(IQueryable<Equipo> consulta, CancellationToken ct) =>
        await Proyectar(consulta).SingleOrDefaultAsync(ct) is { } equipo
            ? (await ConUltimoServicioAsync([equipo with { FotoBorrada = equipo.TieneFoto && await FotoBorradaAsync(equipo.Id, ct) }], ct))[0]
            : null;

    private Task<bool> FotoBorradaAsync(Guid equipoId, CancellationToken ct)
    {
        var huella = ServicioSupresiones.HuellaArchivoBorrado;
        return db.Adjuntos.AnyAsync(a => a.Sha256 == huella && db.Equipos.Any(e => e.Id == equipoId && e.Ficha!.FotoAdjuntoId == a.Id), ct);
    }

    /// <summary>
    /// El equipo como lo ve la API. También lo usan los informes en PDF. La fecha de registro sale solo si se ve el evento de alta: el
    /// filtro global lo esconde a la empresa que recibió el equipo en un traslado, y con él, desde cuándo lo tenía la anterior.
    /// </summary>
    internal static IQueryable<EquipoDto> Proyectar(IQueryable<Equipo> consulta) =>
        consulta.Select(e => new EquipoDto(
            e.Id, e.EmpresaId, e.Empresa.Nombre, e.CodigoQr, e.Tipo, e.Marca, e.Modelo,
            e.Serial, e.CodigoInterno, e.Estado,
            e.Eventos.OfType<EventoAlta>().Any() ? e.RegistradoEn : null,
            e.Eventos.OfType<EventoTraslado>().Max(t => (DateTimeOffset?)t.Fecha) ?? e.RegistradoEn,
            e.Ficha == null ? null : new FichaTecnicaDto(
                e.Ficha.Procesador, e.Ficha.RamGb, e.Ficha.AlmacenamientoTipo, e.Ficha.AlmacenamientoGb,
                e.Ficha.SistemaOperativo, e.Ficha.VersionSo, e.Ficha.UsoPrincipal, e.Ficha.AsignadoA,
                e.Ficha.FechaCompra, e.Ficha.GarantiaHasta, e.Ficha.PlacaBase, e.Ficha.Grafica, e.Ficha.Fuente,
                e.Ficha.Red, e.Ficha.Perifericos, e.Ficha.EstadoFisico, e.Ficha.SoftwarePrincipal, e.Ficha.Antivirus,
                e.Ficha.LicenciasAlDia, e.Ficha.Ubicacion, e.Ficha.HorarioUso),
            e.Ficha != null && e.Ficha.FotoAdjuntoId != null, e.Version)
        {
            QueLePasa = e.Eventos.OfType<EventoAlta>().Select(a => a.QueLePasa).FirstOrDefault(),
            MotivoRechazo = e.Eventos.OfType<EventoRechazo>().Select(r => r.Motivo).FirstOrDefault(),
        });
}
