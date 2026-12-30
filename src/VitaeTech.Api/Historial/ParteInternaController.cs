using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Historial;

/// <summary>
/// Parte interna de los eventos (RF-12): notas, precio y tiempo invertido. Todo el controlador es solo para el admin y
/// sus DTOs son los únicos que llevan esos campos (RNF-02). Además, la tabla tiene su propio filtro global: con un
/// alcance distinto de Total sale vacía. Cambiar una parte interna guarda una versión nueva; ninguna se edita (RNF-03).
/// </summary>
[ApiController]
[Route("api")]
[Tags("Parte interna")]
[Authorize(Policy = Politicas.SoloAdmin)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class ParteInternaController(VitaeDbContext db, IContextoUsuario contexto, TimeProvider reloj) : ControllerBase
{
    /// <summary>Partes internas vigentes de un equipo, una por evento, en el orden de la línea de vida.</summary>
    /// <remarks>De cada evento trae solo la última versión; las anteriores están en <c>GET /api/eventos/{id}/interno</c>.</remarks>
    /// <param name="equipoId">Equipo.</param>
    /// <param name="paginacion">Página y tamaño (máximo 100).</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="400">Página o tamaño fuera de rango.</response>
    /// <response code="404">El equipo no existe.</response>
    [HttpGet("equipos/{equipoId:guid}/interno")]
    [ProducesResponseType<ListaPaginada<ParteInternaDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Vigentes(Guid equipoId, [FromQuery] Paginacion paginacion, CancellationToken ct)
    {
        if (!await db.Equipos.AnyAsync(e => e.Id == equipoId, ct))
        {
            return Problem(title: "Equipo no encontrado", detail: "No existe un equipo con ese id.",
                statusCode: StatusCodes.Status404NotFound);
        }

        var filas = Filas()
            .Where(f => f.Evento.EquipoId == equipoId
                && !db.EventosInternos.Any(otra => otra.EventoId == f.Interna.EventoId && otra.Version > f.Interna.Version))
            .OrderBy(f => VitaeDbContext.FechaVigente(f.Evento.Id)).ThenBy(f => f.Evento.Id);
        return Ok(await Proyectar(filas).PaginarAsync(paginacion, ct));
    }

    /// <summary>Todas las versiones de la parte interna de un evento, de la primera a la vigente.</summary>
    /// <param name="eventoId">Evento.</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="404">El evento no existe.</response>
    [HttpGet("eventos/{eventoId:guid}/interno")]
    [ProducesResponseType<IReadOnlyList<ParteInternaDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Versiones(Guid eventoId, CancellationToken ct)
    {
        if (!await db.Eventos.AnyAsync(e => e.Id == eventoId, ct))
        {
            return EventoNoEncontrado();
        }

        var filas = Filas().Where(f => f.Interna.EventoId == eventoId).OrderBy(f => f.Interna.Version);
        return Ok(await Proyectar(filas).ToListAsync(ct));
    }

    /// <summary>Guarda una versión nueva de la parte interna de un evento (RF-12).</summary>
    /// <remarks>
    /// Trae la parte completa: notas, precio en pesos (entero) y minutos, al menos uno de los tres. La primera vez se deja
    /// vacía <c>versionActual</c>; después se envía la versión que se estaba viendo y el motivo del cambio. Si alguien
    /// guardó otra versión entre tanto, responde 409 y no se pierde nada.
    /// </remarks>
    /// <param name="eventoId">Evento.</param>
    /// <param name="datos">La parte interna completa.</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="201">Guardada; devuelve la versión nueva.</response>
    /// <response code="400">Datos no válidos o falta el motivo del cambio.</response>
    /// <response code="404">El evento no existe.</response>
    /// <response code="409">La versión actual no es la que se envió.</response>
    [HttpPost("eventos/{eventoId:guid}/interno")]
    [EnDemo(PermisoEnDemo.Registra)]
    [ProducesResponseType<ParteInternaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GuardarVersion(Guid eventoId, NuevaVersionInterna datos, CancellationToken ct)
    {
        if (!await db.Eventos.AnyAsync(e => e.Id == eventoId, ct))
        {
            return EventoNoEncontrado();
        }

        var vigente = await db.EventosInternos.Where(i => i.EventoId == eventoId).MaxAsync(i => (int?)i.Version, ct);
        if (vigente != datos.VersionActual)
        {
            return VersionDesactualizada(vigente);
        }

        var nueva = new EventoInterno
        {
            EventoId = eventoId,
            Version = (vigente ?? 0) + 1,
            Notas = Opcional(datos.Notas),
            Precio = datos.Precio,
            MinutosInvertidos = datos.MinutosInvertidos,
            MotivoCambio = Opcional(datos.MotivoCambio),
            Fecha = reloj.GetUtcNow(),
            AutorId = contexto.UsuarioId!.Value,
        };
        db.EventosInternos.Add(nueva);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.EsRestriccion(NombresRestriccion.VersionInternaUnica))
        {
            // Otra petición guardó la misma versión al mismo tiempo; el índice único la frenó.
            return VersionDesactualizada(vigente + 1 ?? 1);
        }

        var dto = await Proyectar(Filas().Where(f => f.Interna.Id == nueva.Id)).SingleAsync(ct);
        return CreatedAtAction(nameof(Versiones), new { eventoId }, dto);
    }

    private IQueryable<Fila> Filas() =>
        from interna in db.EventosInternos
        join evento in db.Eventos on interna.EventoId equals evento.Id
        select new Fila { Interna = interna, Evento = evento };

    private IQueryable<ParteInternaDto> Proyectar(IQueryable<Fila> filas) =>
        filas.Select(f => new ParteInternaDto(
            f.Interna.Id, f.Interna.EventoId, f.Evento.Tipo, VitaeDbContext.FechaVigente(f.Evento.Id),
            db.Servicios.Where(s => s.EventoId == f.Evento.Id).Select(s => (long?)s.NumeroOrden).FirstOrDefault(),
            f.Interna.Version, f.Interna.Notas, f.Interna.Precio, f.Interna.MinutosInvertidos, f.Interna.MotivoCambio,
            f.Interna.Fecha, f.Interna.AutorId, db.Usuarios.Where(u => u.Id == f.Interna.AutorId).Select(u => u.Nombre).First()));

    private ObjectResult VersionDesactualizada(int? vigente) =>
        Problem(title: "La parte interna cambió",
            detail: vigente is null
                ? "El evento aún no tiene parte interna: deja vacía la versión actual."
                : $"La versión vigente es la {vigente}. Vuelve a cargarla y aplica tu cambio sobre ella.",
            statusCode: StatusCodes.Status409Conflict);

    private ObjectResult EventoNoEncontrado() =>
        Problem(title: "Evento no encontrado", detail: "No existe un evento con ese id.", statusCode: StatusCodes.Status404NotFound);

    private static string? Opcional(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    /// <summary>Una parte interna junto a su evento, antes de proyectarla.</summary>
    private sealed class Fila
    {
        public EventoInterno Interna { get; init; } = null!;
        public Evento Evento { get; init; } = null!;
    }
}
