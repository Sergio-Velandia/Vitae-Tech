using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Privacidad;

namespace VitaeTech.Api.Historial;

/// <summary>
/// Lee la línea de vida de un equipo y el detalle de sus servicios. Sirve igual a los dos roles: ninguna consulta toca la
/// parte interna (RNF-02) y el aislamiento lo ponen los filtros globales.
/// <para>
/// Las etapas y los cambios se muestran en su versión vigente: el registro original nunca cambia, así que encima se
/// aplican, en orden, las versiones nuevas de sus correcciones (RF-13). Las fechas de los eventos y el orden de la línea
/// de vida usan la fecha vigente (<see cref="VitaeDbContext.FechaVigente(Guid, DateTimeOffset?)"/>).
/// </para>
/// </summary>
public sealed class LectorHistorial(VitaeDbContext db, IContextoUsuario contexto)
{
    /// <summary>
    /// Qué parte del historial se arma. No es el aislamiento, que ponen los filtros globales: es de qué trata el documento o la
    /// pantalla. Solo el técnico, en la app, ve la vida completa de un equipo que pasó por varias empresas.
    /// </summary>
    /// <param name="EquipoId">El equipo del que trata, si trata de uno.</param>
    /// <param name="EmpresaId">Solo lo de esta empresa. Null: lo de todas.</param>
    /// <param name="Hasta">Como estaba en ese momento: sin lo que se registró, corrigió o subió después.</param>
    private sealed record Recorte(Guid? EquipoId, Guid? EmpresaId, DateTimeOffset? Hasta = null)
    {
        public static readonly Recorte Todo = new(null, null);
    }

    private bool VeTodo => contexto.Alcance == AlcanceDatos.Total;

    /// <summary>Lo de la empresa que hoy tiene el equipo.</summary>
    private async Task<Recorte> DeLaEmpresaActualAsync(Guid equipoId, CancellationToken ct) =>
        new(equipoId, await db.Equipos.Where(e => e.Id == equipoId).Select(e => e.EmpresaId).SingleAsync(ct));

    /// <summary>Una página de la línea de vida, en el orden pedido.</summary>
    public async Task<ListaPaginada<EventoHistorialDto>> HistorialAsync(Guid equipoId, OrdenHistorial orden, Paginacion paginacion,
        CancellationToken ct)
    {
        var recorte = VeTodo ? Recorte.Todo : await DeLaEmpresaActualAsync(equipoId, ct);
        var pagina = await Filas(Ordenados(equipoId, await PiezasMovidasAsync(equipoId, ct), orden, recorte), recorte.Hasta).PaginarAsync(paginacion, ct);
        return new ListaPaginada<EventoHistorialDto>(await DetallarAsync(pagina.Elementos, recorte, ct), pagina.Pagina, pagina.Tamano, pagina.Total);
    }

    /// <summary>
    /// La línea de vida para el PDF del historial, sin páginas y del más antiguo al más reciente. Trae solo lo de la empresa que
    /// tiene el equipo, también si la pide el técnico: ese documento es para ella.
    /// </summary>
    public async Task<List<EventoHistorialDto>> LineaDeVidaAsync(Guid equipoId, CancellationToken ct) =>
        await LineaDeVidaAsync(equipoId, await DeLaEmpresaActualAsync(equipoId, ct), ct);

    /// <summary>Lo mismo, para una empresa que ya no tiene el equipo y como estaba el día del traslado.</summary>
    public Task<List<EventoHistorialDto>> LineaDeVidaHastaAsync(Guid equipoId, Guid empresaId, DateTimeOffset hasta, CancellationToken ct) =>
        LineaDeVidaAsync(equipoId, new Recorte(equipoId, empresaId, hasta), ct);

    private async Task<List<EventoHistorialDto>> LineaDeVidaAsync(Guid equipoId, Recorte recorte, CancellationToken ct)
    {
        var eventos = Ordenados(equipoId, await PiezasMovidasAsync(equipoId, ct), OrdenHistorial.Cronologico, recorte);
        return await DetallarAsync(await Filas(eventos, recorte.Hasta).ToListAsync(ct), recorte, ct);
    }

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
    private IQueryable<Evento> Ordenados(Guid equipoId, List<Guid> piezasMovidas, OrdenHistorial orden, Recorte recorte)
    {
        Expression<Func<Evento, int>> lugar = e => e.Tipo == TipoEvento.Alta ? 0
            : e.Tipo == TipoEvento.Confirmacion || e.Tipo == TipoEvento.Rechazo || e.Tipo == TipoEvento.Traslado ? 1
            : e.Tipo == TipoEvento.Servicio ? 2
            : e.Tipo == TipoEvento.CambioComponente ? 3
            : e.Tipo == TipoEvento.Correccion ? 4
            : 5;
        var eventos = db.Eventos.AsNoTracking().Where(e => e.EquipoId == equipoId || piezasMovidas.Contains(e.Id));
        if (recorte.EmpresaId is { } empresaId)
        {
            eventos = eventos.Where(e => e.EmpresaId == empresaId);
        }

        var hasta = recorte.Hasta;
        if (hasta is not null)
        {
            eventos = eventos.Where(e => e.Fecha <= hasta);
        }

        return orden == OrdenHistorial.Reciente
            ? eventos.OrderByDescending(e => VitaeDbContext.FechaVigente(e.Id, hasta)).ThenByDescending(lugar).ThenByDescending(e => e.Id)
            : eventos.OrderBy(e => VitaeDbContext.FechaVigente(e.Id, hasta)).ThenBy(lugar).ThenBy(e => e.Id);
    }

    /// <summary>Un evento con su detalle, o null si no existe o no es visible. Para responder al técnico lo que acaba de registrar.</summary>
    public async Task<EventoHistorialDto?> EventoAsync(Guid id, CancellationToken ct)
    {
        var filas = await Filas(db.Eventos.AsNoTracking().Where(e => e.Id == id), null).ToListAsync(ct);
        return (await DetallarAsync(filas, Recorte.Todo, ct)).SingleOrDefault();
    }

    /// <summary>
    /// Un servicio con sus etapas y cambios en su versión vigente, o null si no existe o no es visible. Con
    /// <paramref name="paraDocumento"/>, lo mismo para los dos roles: un documento circula.
    /// </summary>
    public async Task<ServicioDto?> ServicioAsync(Guid id, CancellationToken ct, bool paraDocumento = false)
    {
        var recorte = VeTodo && !paraDocumento
            ? Recorte.Todo
            : await db.Eventos.Where(e => e.Id == id).Select(e => new Recorte(e.EquipoId, e.EmpresaId, null)).SingleOrDefaultAsync(ct);
        return recorte is null ? null : (await ServiciosAsync(db.Servicios.Where(s => s.EventoId == id), recorte, ct)).GetValueOrDefault(id);
    }

    /// <summary>Un cambio de componente en su versión vigente, o null si no existe. Para que el técnico lo corrija.</summary>
    public async Task<CambioDto?> CambioAsync(Guid id, CancellationToken ct) =>
        (await CambiosAsync(db.CambiosComponente.Where(c => c.EventoId == id), Recorte.Todo, ct)).SingleOrDefault();

    private IQueryable<FilaEvento> Filas(IQueryable<Evento> eventos, DateTimeOffset? hasta) =>
        eventos.Select(e => new FilaEvento
        {
            Id = e.Id,
            Tipo = e.Tipo,
            Fecha = VitaeDbContext.FechaVigente(e.Id, hasta),
            AutorId = e.AutorId,
            AutorNombre = db.Usuarios.Where(u => u.Id == e.AutorId).Select(u => u.Nombre).First(),
            RolAutor = e.RolAutor,
            Motivo = e is EventoBaja ? ((EventoBaja)e).Motivo : e is EventoRechazo ? ((EventoRechazo)e).Motivo : null,
            VersionAnterior = e is EventoConfirmacion ? ((EventoConfirmacion)e).VersionAnterior : null,
            QueLePasa = e is EventoAlta ? ((EventoAlta)e).QueLePasa : null,
        });

    /// <summary>El detalle de los eventos dados, con una consulta por tipo.</summary>
    private async Task<List<EventoHistorialDto>> DetallarAsync(IReadOnlyList<FilaEvento> filas, Recorte recorte, CancellationToken ct)
    {
        var ids = filas.Select(e => e.Id).ToList();
        var servicios = await ServiciosAsync(db.Servicios.Where(s => ids.Contains(s.EventoId)), recorte, ct);
        var cambios = (await CambiosAsync(db.CambiosComponente.Where(c => ids.Contains(c.EventoId)), recorte, ct)).ToDictionary(c => c.Id);
        var traslados = await db.Traslados.AsNoTracking().Where(t => ids.Contains(t.EventoId))
            .ToDictionaryAsync(t => t.EventoId, t => new TrasladoDto(t.Diagnostico), ct);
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
        { QueLePasa = e.QueLePasa, Traslado = traslados.GetValueOrDefault(e.Id) }).ToList();
    }

    private async Task<Dictionary<Guid, ServicioDto>> ServiciosAsync(IQueryable<Servicio> consulta, Recorte recorte, CancellationToken ct)
    {
        var hasta = recorte.Hasta;
        var huellaBorrado = ServicioSupresiones.HuellaArchivoBorrado;
        var filas = await consulta.AsNoTracking()
            .Select(s => new
            {
                s.EventoId,
                s.Evento.EquipoId,
                s.NumeroOrden,
                Fecha = VitaeDbContext.FechaVigente(s.EventoId, hasta),
                s.Evento.AutorId,
                AutorNombre = db.Usuarios.Where(u => u.Id == s.Evento.AutorId).Select(u => u.Nombre).First(),
                s.LoQueBuscaCliente,
                Etapas = s.Etapas.Select(e => new EtapaDto(
                    e.Etapa, e.Fecha, e.AutorId, db.Usuarios.Where(u => u.Id == e.AutorId).Select(u => u.Nombre).First(),
                    e.Diagnostico, e.SolucionPropuesta, e.LoQueSeHizo, e.Motivo, e.Observacion, false)).ToList(),
                // Solo los datos del adjunto, nunca su contenido.
                Evidencias = s.Evidencias.Where(e => hasta == null || e.Fecha <= hasta).OrderBy(e => e.Fecha).ThenBy(e => e.Id).Select(e => new EvidenciaDto(
                    e.Id, e.Tipo, e.Descripcion, e.Adjunto.TipoContenido, e.Adjunto.TamanoOriginal, e.Fecha, e.AutorId,
                    db.Usuarios.Where(u => u.Id == e.AutorId).Select(u => u.Nombre).First(), e.Adjunto.Sha256 == huellaBorrado)).ToList(),
            })
            .ToListAsync(ct);

        var ids = filas.Select(f => f.EventoId).ToList();
        var cambios = (await CambiosAsync(db.CambiosComponente.Where(c => ids.Contains(c.ServicioId)), recorte, ct)).ToLookup(c => c.ServicioId);
        var correcciones = await VersionesNuevasAsync(ids, hasta, ct);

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

    /// <summary>
    /// Un cambio pudo mover una pieza desde o hacia otro equipo. Si hoy los dos son de empresas distintas, del otro no se dice ni
    /// el código ni el id; el técnico, en la app, sí los ve.
    /// </summary>
    private async Task<List<CambioDto>> CambiosAsync(IQueryable<CambioComponente> consulta, Recorte recorte, CancellationToken ct)
    {
        var (este, limitado) = (recorte.EquipoId, recorte.EmpresaId is not null);
        var cambios = await consulta.AsNoTracking()
            .OrderBy(c => c.Evento.Fecha).ThenBy(c => c.EventoId)
            .Select(c => new
            {
                c.EventoId,
                c.ServicioId,
                NumeroOrden = db.Servicios.Where(s => s.EventoId == c.ServicioId).Select(s => (long?)s.NumeroOrden).FirstOrDefault(),
                c.Clase,
                c.Componente,
                c.Antes,
                c.Despues,
                c.CampoFicha,
                Hecho = db.Equipos.Where(e => e.Id == c.Evento.EquipoId && (!limitado || e.Id == este || e.EmpresaId == c.Evento.EmpresaId))
                    .Select(e => new { e.Id, e.CodigoQr }).FirstOrDefault(),
                Origen = db.Equipos.Where(e => e.Id == c.EquipoOrigenId && (!limitado || e.Id == este || e.EmpresaId == c.Evento.EmpresaId))
                    .Select(e => new { e.Id, e.CodigoQr }).FirstOrDefault(),
                Destino = db.Equipos.Where(e => e.Id == c.EquipoDestinoId && (!limitado || e.Id == este || e.EmpresaId == c.Evento.EmpresaId))
                    .Select(e => new { e.Id, e.CodigoQr }).FirstOrDefault(),
            })
            .AsAsyncEnumerable()
            .Select(c => new CambioDto(
                c.EventoId, c.Hecho?.CodigoQr, c.Hecho is null ? null : c.ServicioId, c.Hecho is null ? null : c.NumeroOrden, c.Clase,
                c.Componente, c.Antes, c.Despues, c.CampoFicha, c.Origen?.Id, c.Origen?.CodigoQr, c.Destino?.Id, c.Destino?.CodigoQr))
            .ToListAsync(ct);

        var correcciones = await VersionesNuevasAsync(cambios.Select(c => c.Id).ToList(), recorte.Hasta, ct);
        return cambios.Select(c => correcciones[c.Id].Aggregate(c, VersionVigente.Aplicar)).ToList();
    }

    /// <summary>Las versiones nuevas de las correcciones de esos eventos, en el orden en que se hicieron.</summary>
    private async Task<ILookup<Guid, JsonElement>> VersionesNuevasAsync(List<Guid> corregidos, DateTimeOffset? hasta, CancellationToken ct)
    {
        if (corregidos.Count == 0)
        {
            return Array.Empty<JsonElement>().ToLookup(_ => Guid.Empty);
        }

        var filas = await db.Correcciones.AsNoTracking()
            .Where(c => c.EventoCorregidoId != null && corregidos.Contains(c.EventoCorregidoId.Value))
            .Where(c => hasta == null || c.Evento.Fecha <= hasta)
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
