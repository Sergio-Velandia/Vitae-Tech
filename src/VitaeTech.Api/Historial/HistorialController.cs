using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Historial;

/// <summary>
/// Historial de los equipos (RF-10 y RF-14): servicios por etapas, cambios de componente y la línea de vida completa.
/// Este controlador NO filtra por empresa: lo hace el filtro global del DbContext (componente Acceso). Ningún DTO de
/// este componente tiene campos internos (RNF-02).
/// </summary>
[ApiController]
[Route("api")]
[Tags("Historial")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class HistorialController(VitaeDbContext db, RegistroServicios registro, LectorHistorial lector) : ControllerBase
{
    /// <summary>Línea de vida del equipo, por páginas (RF-14).</summary>
    /// <remarks>
    /// Cada evento trae su detalle según el tipo: un servicio con sus etapas y cambios, un cambio de componente, una
    /// corrección con su versión anterior y la nueva. Los eventos siguen firmados con el nombre de su autor aunque hoy
    /// esté desactivado. Es la misma respuesta para el admin y para el cliente.
    /// </remarks>
    /// <param name="equipoId">Equipo.</param>
    /// <param name="orden">"cronologico" (por defecto, del evento más antiguo al más reciente) o "reciente" (al revés).</param>
    /// <param name="paginacion">Página y tamaño (máximo 100).</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="400">Orden desconocido, o página o tamaño fuera de rango.</response>
    /// <response code="404">El equipo no existe o no es visible para el usuario.</response>
    [HttpGet("equipos/{equipoId:guid}/historial")]
    [ProducesResponseType<ListaPaginada<EventoHistorialDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Historial(Guid equipoId, [FromQuery] Paginacion paginacion, CancellationToken ct,
        [FromQuery] OrdenHistorial orden = OrdenHistorial.Cronologico)
    {
        if (!await db.Equipos.AnyAsync(e => e.Id == equipoId, ct))
        {
            return EquipoNoEncontrado();
        }

        return Ok(await lector.HistorialAsync(equipoId, orden, paginacion, ct));
    }

    /// <summary>Abre un servicio para un equipo activo (RF-10). Solo admin.</summary>
    /// <remarks>
    /// El servicio entra en Ingreso con lo que busca el cliente y recibe su número de orden. Si el técnico lo anota
    /// después de trabajar, puede enviar también el diagnóstico, el tratamiento (con sus cambios de componente) y la
    /// entrega. Un equipo tiene como máximo un servicio abierto (sin entrega) a la vez.
    /// </remarks>
    /// <response code="201">Abierto; devuelve el servicio.</response>
    /// <response code="400">Datos no válidos, etapas fuera de orden o fechas que retroceden.</response>
    /// <response code="403">El usuario no es admin.</response>
    /// <response code="404">El equipo no existe.</response>
    /// <response code="409">El equipo no está activo o ya tiene un servicio abierto.</response>
    [HttpPost("equipos/{equipoId:guid}/servicios")]
    [EnDemo(PermisoEnDemo.Registra)]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType<ServicioDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AbrirServicio(Guid equipoId, NuevoServicio datos, CancellationToken ct)
    {
        var equipo = await db.Equipos.Include(e => e.Ficha).SingleOrDefaultAsync(e => e.Id == equipoId, ct);
        if (equipo is null)
        {
            return EquipoNoEncontrado();
        }

        if (equipo.Estado != EstadoEquipo.Activo)
        {
            return Problem(title: "Equipo no activo",
                detail: $"Solo se registran servicios de un equipo activo y este está \"{ConvertidorEnumSnakeCase<EstadoEquipo>.ATexto(equipo.Estado)}\".",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (datos.Entrega is null && await registro.TieneServicioAbiertoAsync(equipoId, ct))
        {
            return ServicioAbierto();
        }

        if (datos.Tratamiento is { } tratamiento && equipo.Version != tratamiento.VersionEquipo)
        {
            return this.EquipoCambio();
        }

        var fecha = datos.Fecha ?? registro.Ahora;
        if (await registro.LlegadaPorTrasladoAsync(equipoId, ct) is { } llegada && fecha < llegada)
        {
            ModelState.AddModelError(nameof(NuevoServicio.Fecha),
                "El equipo todavía no era de esta empresa en esa fecha. Un servicio nuevo no puede ser anterior al traslado.");
            return ValidationProblem(ModelState);
        }

        var evento = registro.Abrir(equipo, datos.LoQueBuscaCliente, fecha);
        if (!await registro.AgregarEtapasAsync(evento.Servicio, equipo, fecha, datos.Diagnostico, datos.Tratamiento, datos.Entrega,
                ModelState, ct))
        {
            return ValidationProblem(ModelState);
        }

        if (await GuardarAsync(() => AperturaPerdidaAsync(equipoId, ct), ct) is { } conflicto)
        {
            return conflicto;
        }

        var dto = await lector.ServicioAsync(evento.Id, ct);
        return CreatedAtAction(nameof(ObtenerServicio), new { id = evento.Id }, dto);
    }

    /// <summary>Obtiene un servicio con sus etapas y sus cambios de componente.</summary>
    /// <remarks>Un servicio de un equipo de otra empresa responde 404, igual que uno inexistente.</remarks>
    /// <param name="id">Id del servicio (el de su evento).</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="404">No existe o no es visible para el usuario.</response>
    [HttpGet("servicios/{id:guid}")]
    [ProducesResponseType<ServicioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ObtenerServicio(Guid id, CancellationToken ct) =>
        await lector.ServicioAsync(id, ct) is { } servicio ? Ok(servicio) : ServicioNoEncontrado();

    /// <summary>Avanza un servicio a su etapa siguiente (RF-10). Solo admin.</summary>
    /// <remarks>
    /// Las etapas van en orden: Ingreso, Diagnóstico, Tratamiento y Entrega, una vez cada una. El cuerpo trae solo la
    /// etapa que sigue. En Tratamiento se registran los cambios de componente o de software: cada uno queda como evento y,
    /// si toca un campo de la ficha, la ficha se actualiza. La Entrega cierra el servicio.
    /// </remarks>
    /// <response code="200">Registrada; devuelve el servicio.</response>
    /// <response code="400">Datos no válidos o una fecha anterior a la etapa previa.</response>
    /// <response code="403">El usuario no es admin.</response>
    /// <response code="404">El servicio no existe.</response>
    /// <response code="409">No es la etapa que sigue, el servicio ya se entregó, o alguien registró la etapa al mismo tiempo.</response>
    [HttpPost("servicios/{id:guid}/etapas")]
    [EnDemo(PermisoEnDemo.Registra)]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType<ServicioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AvanzarServicio(Guid id, AvanceServicio datos, CancellationToken ct)
    {
        var servicio = await db.Servicios.Include(s => s.Etapas).Include(s => s.Evento).SingleOrDefaultAsync(s => s.EventoId == id, ct);
        if (servicio is null)
        {
            return ServicioNoEncontrado();
        }

        var ultima = servicio.Etapas.MaxBy(e => e.Etapa)!;
        if (ultima.Etapa == Etapa.Entrega)
        {
            return Problem(title: "Servicio entregado",
                detail: "Este servicio ya se entregó. Para registrar más trabajo, abre un servicio nuevo.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var siguiente = ultima.Etapa + 1;
        if (datos.EtapaEnviada() != siguiente)
        {
            return Problem(title: "No es la etapa que sigue",
                detail: $"El servicio está en \"{ConvertidorEnumSnakeCase<Etapa>.ATexto(ultima.Etapa)}\": la etapa que sigue es \"{ConvertidorEnumSnakeCase<Etapa>.ATexto(siguiente)}\".",
                statusCode: StatusCodes.Status409Conflict);
        }

        var equipo = await db.Equipos.Include(e => e.Ficha).SingleAsync(e => e.Id == servicio.Evento.EquipoId, ct);
        if (datos.Tratamiento is { } tratamiento && equipo.Version != tratamiento.VersionEquipo)
        {
            return this.EquipoCambio();
        }

        if (!await registro.AgregarEtapasAsync(servicio, equipo, ultima.Fecha, datos.Diagnostico, datos.Tratamiento, datos.Entrega,
                ModelState, ct))
        {
            return ValidationProblem(ModelState);
        }

        if (await GuardarAsync(() => EtapaPerdidaAsync(id, siguiente, ct), ct) is { } conflicto)
        {
            return conflicto;
        }

        return Ok(await lector.ServicioAsync(id, ct));
    }

    /// <summary>Guarda; traduce a 409 las reglas que la base revisa al confirmar (dos peticiones a la vez).</summary>
    /// <param name="alPerder">Qué responder si otra petición cambió el equipo a la vez: el motivo exacto, si se sabe.</param>
    /// <param name="ct">Cancelación.</param>
    private async Task<IActionResult?> GuardarAsync(Func<Task<ObjectResult>> alPerder, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return await alPerder();
        }
        catch (Exception ex) when (ex.EsRestriccion(NombresRestriccion.UnServicioAbierto))
        {
            return ServicioAbierto();
        }
        catch (Exception ex) when (ex.EsRestriccion(NombresRestriccion.EtapaUnica))
        {
            return EtapaRegistrada();
        }
    }

    private async Task<ObjectResult> AperturaPerdidaAsync(Guid equipoId, CancellationToken ct) =>
        await registro.TieneServicioAbiertoAsync(equipoId, ct) ? ServicioAbierto() : this.EquipoCambio();

    private async Task<ObjectResult> EtapaPerdidaAsync(Guid servicioId, Etapa etapa, CancellationToken ct) =>
        await db.EtapasServicio.AnyAsync(e => e.ServicioId == servicioId && e.Etapa == etapa, ct) ? EtapaRegistrada() : this.EquipoCambio();

    private ObjectResult EtapaRegistrada() =>
        Problem(title: "Etapa ya registrada",
            detail: "Alguien registró esta etapa al mismo tiempo. Vuelve a cargar el servicio y revisa en qué etapa está.",
            statusCode: StatusCodes.Status409Conflict);

    private ObjectResult ServicioAbierto() =>
        Problem(title: "Servicio abierto",
            detail: "El equipo ya tiene un servicio abierto. Registra su entrega antes de abrir otro.",
            statusCode: StatusCodes.Status409Conflict);

    private ObjectResult EquipoNoEncontrado() =>
        Problem(title: "Equipo no encontrado", detail: "No existe un equipo con ese id o no tienes acceso a él.",
            statusCode: StatusCodes.Status404NotFound);

    private ObjectResult ServicioNoEncontrado() =>
        Problem(title: "Servicio no encontrado", detail: "No existe un servicio con ese id o no tienes acceso a él.",
            statusCode: StatusCodes.Status404NotFound);
}
