using System.Net.Mime;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Adjuntos;

/// <summary>
/// Evidencias de los servicios y foto de la ficha (RF-11, RNF-11). Subir es solo del admin; descargar, de los dos roles.
/// El aislamiento lo ponen los filtros globales: lo de otra empresa responde 404, igual que lo inexistente.
/// </summary>
[ApiController]
[Route("api")]
[Tags("Historial")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class AdjuntosController(
    VitaeDbContext db,
    NormalizadorArchivos normalizador,
    IAlmacenAdjuntos almacen,
    LectorHistorial lector,
    IContextoUsuario contexto,
    TimeProvider reloj,
    IOptions<OpcionesAdjuntos> opciones) : ControllerBase
{
    /// <summary>Sube una evidencia a un servicio (RF-11). Solo admin.</summary>
    /// <remarks>
    /// El tipo se valida por el contenido del archivo, no por la extensión. Una foto se guarda como JPEG y una captura
    /// como PNG, de máximo 2048 px por el lado largo y sin metadatos (se pierde el GPS). Un resultado de herramienta va en
    /// PDF, que se guarda tal cual, o en texto UTF-8. Hasta 10 MB por archivo y 20 evidencias por servicio. El cliente ve
    /// todas las evidencias.
    /// </remarks>
    /// <response code="201">Subida; devuelve la evidencia.</response>
    /// <response code="400">Datos no válidos o archivo vacío.</response>
    /// <response code="403">El usuario no es admin.</response>
    /// <response code="404">El servicio no existe.</response>
    /// <response code="409">El servicio ya tiene el máximo de evidencias.</response>
    /// <response code="413">El archivo pasa de 10 MB o la imagen, de 40 megapíxeles.</response>
    /// <response code="415">El tipo de archivo no se admite para ese tipo de evidencia.</response>
    [HttpPost("servicios/{id:guid}/evidencias")]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(OpcionesAdjuntos.TopePeticionBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = OpcionesAdjuntos.TopePeticionBytes)]
    [ProducesResponseType<EvidenciaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<IActionResult> SubirEvidencia(Guid id, [FromForm] NuevaEvidencia datos, CancellationToken ct)
    {
        var servicioDe = await db.Servicios.Where(s => s.EventoId == id)
            .Select(s => new { s.Evento.EquipoId, s.Evento.EmpresaId }).SingleOrDefaultAsync(ct);
        if (servicioDe is null)
        {
            return Problem(title: "Servicio no encontrado", detail: "No existe un servicio con ese id.", statusCode: StatusCodes.Status404NotFound);
        }

        var maximo = opciones.Value.EvidenciasPorServicio;
        if (await db.Evidencias.CountAsync(e => e.ServicioId == id, ct) >= maximo)
        {
            return Problem(title: "Máximo de evidencias",
                detail: $"Este servicio ya tiene {maximo} evidencias, el máximo. Si hace falta otra, abre un servicio nuevo.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var tipo = ConvertidorEnumSnakeCase<TipoEvidencia>.DesdeTexto(datos.Tipo!);
        var destino = tipo switch
        {
            TipoEvidencia.Foto => DestinoArchivo.Foto,
            TipoEvidencia.Captura => DestinoArchivo.Captura,
            _ => DestinoArchivo.ResultadoHerramienta,
        };
        var (archivo, rechazo) = await NormalizarAsync(datos.Archivo!, destino, ct);
        if (rechazo is not null)
        {
            return rechazo;
        }

        var ahora = reloj.GetUtcNow();
        var autor = contexto.UsuarioId!.Value;
        var evidencia = new Evidencia
        {
            ServicioId = id,
            Tipo = tipo,
            Descripcion = string.IsNullOrWhiteSpace(datos.Descripcion) ? null : datos.Descripcion.Trim(),
            Adjunto = almacen.Agregar(servicioDe.EquipoId, servicioDe.EmpresaId, archivo!, autor, ahora),
            Fecha = ahora,
            AutorId = autor,
        };
        db.Evidencias.Add(evidencia);
        await db.SaveChangesAsync(ct);

        var servicio = await lector.ServicioAsync(id, ct);
        return CreatedAtAction(nameof(DescargarEvidencia), new { id = evidencia.Id }, servicio!.Evidencias.Single(e => e.Id == evidencia.Id));
    }

    /// <summary>Descarga el archivo de una evidencia.</summary>
    /// <remarks>
    /// Las imágenes se muestran en línea; el PDF y el texto se descargan. El nombre del archivo lo pone la API. Una evidencia
    /// de otra empresa responde 404, igual que una inexistente.
    /// </remarks>
    /// <param name="id">Evidencia.</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="200">El archivo.</response>
    /// <response code="404">No existe o no es visible para el usuario.</response>
    [HttpGet("evidencias/{id:guid}/contenido")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "image/jpeg", "image/png", "application/pdf", "text/plain")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DescargarEvidencia(Guid id, CancellationToken ct) =>
        await almacen.LeerAsync(db.Evidencias.Where(e => e.Id == id).Select(e => e.Adjunto), ct) is { } archivo
            ? Entregar(archivo, $"evidencia-{id}")
            : Problem(title: "Evidencia no encontrada", detail: "No existe una evidencia con ese id o no tienes acceso a ella.",
                statusCode: StatusCodes.Status404NotFound);

    /// <summary>Sube o cambia la foto del equipo en su ficha. Solo admin.</summary>
    /// <remarks>
    /// Se guarda como JPEG de máximo 2048 px y sin metadatos. Queda como una corrección de la ficha: la foto anterior se
    /// conserva y el historial muestra el cambio.
    /// </remarks>
    /// <response code="201">Guardada; devuelve el evento de la corrección.</response>
    /// <response code="400">Datos no válidos o archivo vacío.</response>
    /// <response code="403">El usuario no es admin.</response>
    /// <response code="404">El equipo no existe.</response>
    /// <response code="409">El equipo está pendiente o rechazado, no tiene ficha, o alguien lo cambió al mismo tiempo.</response>
    /// <response code="413">El archivo pasa de 10 MB o la imagen, de 40 megapíxeles.</response>
    /// <response code="415">No es JPEG, PNG ni WebP.</response>
    [HttpPost("equipos/{id:guid}/foto")]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(OpcionesAdjuntos.TopePeticionBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = OpcionesAdjuntos.TopePeticionBytes)]
    [ProducesResponseType<EventoHistorialDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<IActionResult> SubirFoto(Guid id, [FromForm] NuevaFoto datos, CancellationToken ct)
    {
        var equipo = await db.Equipos.Include(e => e.Ficha).SingleOrDefaultAsync(e => e.Id == id, ct);
        if (equipo is null)
        {
            return EquipoNoEncontrado();
        }

        if (equipo.Estado is EstadoEquipo.Pendiente or EstadoEquipo.Rechazado || equipo.Ficha is null)
        {
            return Problem(title: "No se puede cambiar la foto",
                detail: equipo.Ficha is null
                    ? "El equipo no tiene ficha técnica; la foto va en la ficha."
                    : "La foto se agrega a un equipo confirmado. Confirma primero el equipo pendiente.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (equipo.Version != datos.VersionEquipo)
        {
            return this.EquipoCambio();
        }

        var (archivo, rechazo) = await NormalizarAsync(datos.Archivo!, DestinoArchivo.Foto, ct);
        if (rechazo is not null)
        {
            return rechazo;
        }

        var ahora = reloj.GetUtcNow();
        var autor = contexto.UsuarioId!.Value;
        var anterior = equipo.Ficha.FotoAdjuntoId;
        var adjunto = almacen.Agregar(equipo.Id, equipo.EmpresaId, archivo!, autor, ahora);
        equipo.Ficha.FotoAdjuntoId = adjunto.Id;
        var evento = new EventoCorreccion
        {
            EquipoId = equipo.Id,
            EmpresaId = equipo.EmpresaId,
            Fecha = ahora,
            AutorId = autor,
            RolAutor = Rol.Admin,
            Correccion = new Correccion
            {
                Objetivo = ObjetivoCorreccion.Equipo,
                Motivo = datos.Motivo?.Trim() ?? (anterior is null ? "Se agregó la foto del equipo." : "Se cambió la foto del equipo."),
                VersionAnterior = Version(anterior),
                VersionNueva = Version(adjunto.Id),
            },
        };
        db.Eventos.Add(evento);
        // Como toda corrección, pasa por el control de concurrencia del equipo.
        db.Entry(equipo).Property(e => e.Estado).IsModified = true;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return this.EquipoCambio();
        }

        return CreatedAtAction(nameof(DescargarFoto), new { id }, await lector.EventoAsync(evento.Id, ct));
    }

    /// <summary>Descarga la foto del equipo.</summary>
    /// <param name="id">Equipo.</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="200">La foto, en JPEG.</response>
    /// <response code="404">El equipo no existe, no es visible o no tiene foto.</response>
    [HttpGet("equipos/{id:guid}/foto")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "image/jpeg")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DescargarFoto(Guid id, CancellationToken ct)
    {
        var visibles = db.Adjuntos.Where(a => db.Equipos.Any(e => e.Id == id && e.Ficha != null && e.Ficha.FotoAdjuntoId == a.Id));
        return await almacen.LeerAsync(visibles, ct) is { } archivo
            ? Entregar(archivo, $"equipo-{id}")
            : Problem(title: "Foto no encontrada", detail: "El equipo no existe, no tienes acceso a él o no tiene foto.",
                statusCode: StatusCodes.Status404NotFound);
    }

    /// <summary>Lee el archivo subido con el límite de tamaño y lo valida.</summary>
    private async Task<(ArchivoNormalizado? Archivo, IActionResult? Rechazo)> NormalizarAsync(IFormFile subido, DestinoArchivo destino,
        CancellationToken ct)
    {
        var maximo = opciones.Value.TamanoMaximoBytes;
        if (subido.Length > maximo)
        {
            return (null, Problem(title: "Archivo demasiado grande",
                detail: $"El archivo pesa {subido.Length / (1024 * 1024.0):0.#} MB; el máximo es {maximo / (1024 * 1024.0):0.#} MB.",
                statusCode: StatusCodes.Status413PayloadTooLarge));
        }

        using var memoria = new MemoryStream((int)subido.Length);
        await subido.CopyToAsync(memoria, ct);
        var (archivo, rechazo) = normalizador.Normalizar(memoria.ToArray(), destino);
        return rechazo is null
            ? (archivo, null)
            : (null, Problem(title: rechazo.Titulo, detail: rechazo.Detalle, statusCode: rechazo.Codigo));
    }

    /// <summary>
    /// Entrega un archivo guardado con cabeceras que impiden que el navegador lo interprete como otra cosa: el tipo
    /// guardado con nosniff, una CSP que no deja ejecutar nada, sin caché compartida y con el nombre que pone la API.
    /// </summary>
    private FileContentResult Entregar(ArchivoParaEntregar archivo, string nombre)
    {
        var (extension, enLinea) = archivo.TipoContenido switch
        {
            Adjunto.Jpeg => ("jpg", true),
            Adjunto.Png => ("png", true),
            Adjunto.Pdf => ("pdf", false),
            _ => ("txt", false),
        };
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        Response.Headers[HeaderNames.ContentSecurityPolicy] = "default-src 'none'; sandbox";
        Response.Headers[HeaderNames.CacheControl] = "private, no-store";
        var tipo = archivo.TipoContenido == Adjunto.Texto ? "text/plain; charset=utf-8" : archivo.TipoContenido;
        if (!enLinea)
        {
            return File(archivo.Contenido, tipo, $"{nombre}.{extension}");
        }

        Response.Headers[HeaderNames.ContentDisposition] = new ContentDisposition { Inline = true, FileName = $"{nombre}.{extension}" }.ToString();
        return File(archivo.Contenido, tipo);
    }

    private static string Version(Guid? foto) =>
        new JsonObject { ["ficha"] = new JsonObject { ["fotoAdjuntoId"] = foto?.ToString() } }.ToJsonString(DatosEquipo.Json);

    private ObjectResult EquipoNoEncontrado() =>
        Problem(title: "Equipo no encontrado", detail: "No existe un equipo con ese id.", statusCode: StatusCodes.Status404NotFound);
}
