using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Privacidad;

/// <summary>Aviso de privacidad, política de tratamiento y autorización (Ley 1581, RF-21).</summary>
[ApiController]
[Route("api/privacidad")]
[Tags("Privacidad")]
[Produces("application/json")]
public sealed class PrivacidadController(
    VitaeDbContext db, ServicioAutorizaciones autorizaciones, IContextoUsuario contexto, IOptions<OpcionesTecnico> tecnico) : ControllerBase
{
    /// <summary>El aviso y la política vigentes, o los de una versión anterior. No pide sesión.</summary>
    /// <param name="version">Opcional: una versión anterior, por ejemplo la que alguien autorizó.</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="404">Esa versión no existe.</response>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<PrivacidadDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Consultar([FromQuery] int? version, CancellationToken ct)
    {
        var vigente = await autorizaciones.VigenteAsync(ct);
        var publicado = version is null || version == vigente.Version
            ? vigente
            : await db.AvisosPublicados.AsNoTracking().SingleOrDefaultAsync(a => a.Version == version, ct);
        return publicado is null
            ? Problem(title: "Versión no encontrada", detail: "No hay un aviso publicado con ese número.", statusCode: StatusCodes.Status404NotFound)
            // Los datos de contacto son siempre los de hoy: una versión vieja puede tener un correo que ya no se lee.
            : Ok(new PrivacidadDto(publicado.Version, publicado.PublicadoEn, PublicadorAvisos.ParaMostrar(publicado.Aviso, tecnico.Value),
                PublicadorAvisos.ParaMostrar(publicado.Politica, tecnico.Value), tecnico.Value.NombreComercial.Trim(), tecnico.Value.Correo.Trim(),
                tecnico.Value.MostrarTelefono ? tecnico.Value.Telefono.Trim() : null));
    }

    /// <summary>Autoriza el tratamiento de los datos personales de quien inició sesión. Solo clientes.</summary>
    /// <remarks>El técnico es el responsable del tratamiento: no se le pide. Repetirla no cambia nada.</remarks>
    /// <response code="204">Autorizado.</response>
    /// <response code="400">Falta la versión o la casilla.</response>
    /// <response code="409">El aviso cambió en algo importante mientras lo leía (<c>codigo: aviso_cambio</c>), o es el técnico.</response>
    [HttpPost("autorizacion")]
    [EnDemo(PermisoEnDemo.SinCupo)]
    [SirveSinAutorizacion]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Autorizar(AutorizarTratamiento datos, CancellationToken ct)
    {
        if (contexto.Alcance == AlcanceDatos.Total)
        {
            return Problem(title: "No hace falta", detail: "El técnico es el responsable del tratamiento: no autoriza el uso de sus propios datos.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (!datos.Acepto)
        {
            ModelState.AddModelError(nameof(datos.Acepto), Mensajes.FaltaCasilla);
            return ValidationProblem(ModelState);
        }

        if (!await autorizaciones.SirveAsync(datos.VersionAviso!.Value, ct))
        {
            return this.AvisoCambio();
        }

        await autorizaciones.RegistrarAsync(contexto.UsuarioId!.Value, datos.VersionAviso.Value, MedioAutorizacion.AlEntrar, ct);
        return NoContent();
    }
}

internal static class RespuestasPrivacidad
{
    /// <summary>En <c>codigo</c> del 409: la app vuelve a mostrar el aviso, con la casilla sin marcar.</summary>
    public const string CodigoAvisoCambio = "aviso_cambio";

    public static ObjectResult AvisoCambio(this ControllerBase controlador) => controlador.Problem(title: "El aviso cambió",
        detail: "Publicamos un aviso nuevo mientras leías este. Léelo y vuelve a marcar la casilla.",
        statusCode: StatusCodes.Status409Conflict, extensions: new Dictionary<string, object?> { ["codigo"] = CodigoAvisoCambio });
}
