using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;

namespace VitaeTech.Api.Informes;

/// <summary>
/// Informes en PDF (CU-11): el historial de un equipo y la orden de servicio. Los descargan los dos roles. Este
/// controlador NO filtra por empresa: lo hace el filtro global del DbContext, así que lo de otra empresa responde 404.
/// Los documentos se arman solo con los DTO del historial, que no tienen campos internos (RNF-02).
/// </summary>
[ApiController]
[Route("api")]
[Tags("Informes")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class InformesController(
    VitaeDbContext db,
    LectorHistorial lector,
    LectorTraslados traslados,
    IOptions<OpcionesApp> opcionesApp,
    IOptions<OpcionesTecnico> tecnico,
    TimeProvider reloj) : ControllerBase
{
    /// <summary>Historial del equipo en PDF, para imprimir o enviar (CU-11).</summary>
    /// <remarks>
    /// Arriba, los datos del técnico (App__Tecnico__*) y el QR del equipo. Después, un resumen, los datos del equipo, la ficha
    /// técnica y la línea de vida completa, con las fechas en hora de Colombia; las correcciones marcan lo que cambió. Es el mismo documento
    /// para el admin y para el cliente: nunca lleva la parte interna. Tampoco lleva "asignado a" ni nombres de personas,
    /// porque circula impreso; eso, y los archivos de las evidencias, se consultan en la app, a la que enlaza.
    /// Si el equipo se trasladó, trae solo lo de la empresa que lo tiene y dice que hay más registros, sin contarlos.
    /// </remarks>
    /// <param name="id">Equipo.</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="200">El PDF, como descarga (historial-VT-XXXXXXXX.pdf).</response>
    /// <response code="404">El equipo no existe o no es visible para el usuario.</response>
    /// <response code="409">El equipo está pendiente de revisión o se rechazó: sus datos no están confirmados.</response>
    [HttpGet("equipos/{id:guid}/historial.pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Historial(Guid id, CancellationToken ct)
    {
        var equipo = await LectorEquipos.Proyectar(db.Equipos.AsNoTracking().Where(e => e.Id == id)).SingleOrDefaultAsync(ct);
        if (equipo is null)
        {
            return Problem(title: "Equipo no encontrado", detail: "No existe un equipo con ese id o no tienes acceso a él.",
                statusCode: StatusCodes.Status404NotFound);
        }

        if (equipo.Estado is EstadoEquipo.Pendiente or EstadoEquipo.Rechazado)
        {
            return Problem(title: "El equipo no está confirmado",
                detail: "El historial en PDF se genera cuando el técnico confirma el equipo: antes, nadie ha comprobado sus datos.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var eventos = await lector.LineaDeVidaAsync(id, ct);
        // La misma dirección que lleva el QR de la etiqueta pegada en el equipo.
        var urlFicha = EtiquetaActivo.UrlDelEquipo(opcionesApp.Value.UrlFrontend, equipo.CodigoQr);
        return Pdf(PdfHistorial.Generar(equipo, eventos, urlFicha, tecnico.Value, reloj.GetUtcNow()), $"historial-{equipo.CodigoQr}.pdf");
    }

    /// <summary>Historial en PDF para la empresa que tenía el equipo antes de un traslado (RF-20). Solo admin.</summary>
    /// <remarks>
    /// Los registros de esa empresa y los datos del equipo como estaban ese día. No dice que hubo un traslado ni nombra a la
    /// empresa nueva, no trae nada posterior y va sin el QR ni el enlace, que ya no le abrirían. Se puede volver a sacar cuando
    /// haga falta.
    /// </remarks>
    /// <param name="id">Traslado (el id de su evento).</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="200">El PDF, como descarga (historial-VT-XXXXXXXX-hasta-2026-12-26.pdf).</response>
    /// <response code="403">El usuario no es admin.</response>
    /// <response code="404">El traslado no existe.</response>
    [HttpGet("traslados/{id:guid}/historial.pdf")]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> HistorialDeLaEmpresaAnterior(Guid id, CancellationToken ct)
    {
        if (await traslados.EquipoAntesDeAsync(id, ct) is not { } antes)
        {
            return Problem(title: "Traslado no encontrado", detail: "No existe un traslado con ese id.", statusCode: StatusCodes.Status404NotFound);
        }

        var eventos = await lector.LineaDeVidaHastaAsync(antes.Equipo.Id, antes.Equipo.EmpresaId, antes.Fecha, ct);
        return Pdf(PdfHistorial.Generar(antes.Equipo, eventos, string.Empty, tecnico.Value, reloj.GetUtcNow(), antes.Fecha),
            $"historial-{antes.Equipo.CodigoQr}-hasta-{TextosPdf.FechaDeArchivo(antes.Fecha)}.pdf");
    }

    /// <summary>Orden de servicio en PDF, para imprimir y firmar.</summary>
    /// <remarks>
    /// Identifica a las dos partes: arriba los datos del técnico (nombre comercial, teléfono, correo y NIT/RUT si lo hay,
    /// de las variables App__Tecnico__*) y el nombre de la empresa o persona natural cliente. Número de orden en rojo,
    /// sello EN CURSO o ENTREGADO, lo registrado en cada etapa y espacios para la firma del cliente y del técnico. No
    /// lleva precio ni los nombres de quienes registraron cada etapa. Por defecto trae solo la copia del cliente; con <c>copias=todas</c> trae
    /// tres (cliente, técnico y archivo), cada una en su página, en papel blanco y con una franja de color distinta.
    /// </remarks>
    /// <param name="id">Servicio.</param>
    /// <param name="copias" example="cliente">"cliente" (por defecto) o "todas".</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="200">El PDF, como descarga (orden-000128.pdf).</response>
    /// <response code="400">El valor de <c>copias</c> no es válido.</response>
    /// <response code="404">El servicio no existe o no es visible para el usuario.</response>
    [HttpGet("servicios/{id:guid}/orden.pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Orden(Guid id, [FromQuery] string? copias, CancellationToken ct)
    {
        IReadOnlyList<CopiaOrden>? seleccion = copias?.Trim().ToLowerInvariant() switch
        {
            null or "" or "cliente" => [CopiaOrden.Cliente],
            "todas" => [CopiaOrden.Cliente, CopiaOrden.Tecnico, CopiaOrden.Archivo],
            _ => null,
        };
        if (seleccion is null)
        {
            ModelState.AddModelError(nameof(copias), "Elige \"cliente\" para imprimir solo la copia del cliente o \"todas\" para las tres.");
            return ValidationProblem(ModelState);
        }

        var servicio = await lector.ServicioAsync(id, ct, paraDocumento: true);
        if (servicio is null)
        {
            return Problem(title: "Servicio no encontrado", detail: "No existe un servicio con ese id o no tienes acceso a él.",
                statusCode: StatusCodes.Status404NotFound);
        }

        // Si el servicio es visible, su equipo también: los dos pasan por el mismo filtro de empresa. Si el equipo ya es de otra
        // empresa (solo llega aquí el técnico), la orden sigue a nombre de la que lo llevó, con los datos de entonces.
        var equipo = await traslados.EquipoDelServicioAsync(servicio, ct)
            ?? await LectorEquipos.Proyectar(db.Equipos.AsNoTracking().Where(e => e.Id == servicio.EquipoId)).SingleAsync(ct);
        var nombre = $"orden-{TextosPdf.NumeroOrden(servicio.NumeroOrden)}{(seleccion.Count > 1 ? "-tres-copias" : string.Empty)}.pdf";
        return Pdf(PdfOrdenServicio.Generar(equipo, servicio, seleccion, tecnico.Value, reloj.GetUtcNow()), nombre);
    }

    /// <summary>Como las descargas de adjuntos: nosniff, una CSP que no deja ejecutar nada y sin caché.</summary>
    private FileContentResult Pdf(byte[] contenido, string nombre)
    {
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        Response.Headers[HeaderNames.ContentSecurityPolicy] = "default-src 'none'; sandbox";
        Response.Headers[HeaderNames.CacheControl] = "private, no-store";
        return File(contenido, "application/pdf", nombre);
    }
}
