using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Privacidad;

namespace VitaeTech.Api.Autenticacion;

/// <summary>Inicio de sesión, renovación de sesión y datos del usuario actual.</summary>
[ApiController]
[Route("api/auth")]
[Tags("Autenticación")]
[Produces("application/json")]
public sealed class AutenticacionController(ServicioAutenticacion auth, VitaeDbContext db, LimitadorLogin limitador) : ControllerBase
{
    private const string MensajeCredenciales = "El correo o la contraseña no son correctos.";

    /// <summary>Inicia sesión con correo y contraseña.</summary>
    /// <remarks>
    /// Devuelve un token de acceso (15 min) en el cuerpo y deja el refresh token (7 días) en la cookie HttpOnly
    /// `vitae_sesion`, que solo se envía a `/api/auth` y que el JavaScript de la página no puede leer.
    /// Si el correo no existe, la contraseña es incorrecta o la cuenta está inactiva,
    /// la respuesta es siempre la misma: 401 con el mismo mensaje.
    /// </remarks>
    /// <response code="200">Sesión iniciada.</response>
    /// <response code="401">Credenciales no válidas.</response>
    /// <response code="429">
    /// Demasiados intentos con ese correo desde la misma IP (5 por minuto), o con cualquier correo desde la misma IP
    /// (30 por minuto). Espera los segundos que indica Retry-After.
    /// </response>
    [HttpPost("login")]
    [EnDemo(PermisoEnDemo.Bloqueada)]
    [AllowAnonymous]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<RespuestaTokens>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> IniciarSesion(SolicitudLogin solicitud, CancellationToken ct)
    {
        using var intento = limitador.Intentar(LimiteIntentos.Ip(HttpContext), ServicioAutenticacion.NormalizarCorreo(solicitud.Correo));
        if (!intento.IsAcquired)
        {
            await LimiteIntentos.ResponderRechazoAsync(HttpContext, intento);
            return new EmptyResult();
        }

        var sesion = await auth.IniciarSesionAsync(solicitud.Correo, solicitud.Contrasena, ct);
        if (sesion is null)
        {
            return Problem(title: "Credenciales no válidas", detail: MensajeCredenciales, statusCode: StatusCodes.Status401Unauthorized);
        }

        CookieSesion.Escribir(Response, sesion.RefreshToken, sesion.Respuesta.RefreshExpiraEn);
        return Ok(sesion.Respuesta);
    }

    /// <summary>Renueva la sesión con la cookie `vitae_sesion`.</summary>
    /// <remarks>
    /// No lleva cuerpo: el navegador envía la cookie solo. El refresh token usado se invalida y la cookie queda con
    /// uno nuevo (rotación). Repetir el mismo refresh token en los 10 segundos siguientes devuelve la misma sesión, por
    /// si la respuesta se perdió. Presentarlo más tarde se toma como robo: se revocan TODAS las sesiones del usuario.
    /// </remarks>
    /// <response code="200">Sesión renovada: nuevo token de acceso y cookie renovada.</response>
    /// <response code="401">Falta la cookie o su refresh token no es válido, venció o ya se usó. La cookie se borra.</response>
    /// <response code="429">Demasiadas renovaciones desde la misma IP (60 por minuto): espera los segundos que indica Retry-After.</response>
    [HttpPost("refresh")]
    [EnDemo(PermisoEnDemo.SinCupo)]
    [AllowAnonymous]
    [EnableRateLimiting(LimiteIntentos.PoliticaRenovacion)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<RespuestaTokens>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Renovar(CancellationToken ct)
    {
        var refresh = CookieSesion.Leer(Request);
        var sesion = refresh is null ? null : await auth.RenovarAsync(refresh, ct);
        if (sesion is null)
        {
            CookieSesion.Borrar(Response);
            return Problem(title: "Sesión no válida", detail: "Tu sesión terminó. Inicia sesión de nuevo.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        CookieSesion.Escribir(Response, sesion.RefreshToken, sesion.Respuesta.RefreshExpiraEn);
        return Ok(sesion.Respuesta);
    }

    /// <summary>Cierra la sesión: revoca el refresh token de la cookie y la borra.</summary>
    /// <remarks>
    /// No pide el token de acceso, porque puede haber vencido. Responde 204 aunque no haya cookie o ya no sirva, así
    /// que se puede llamar siempre al salir. El token de acceso sigue sirviendo hasta que vence (15 min): el frontend lo
    /// descarta de la memoria.
    /// </remarks>
    /// <response code="204">Sesión cerrada.</response>
    /// <response code="429">Demasiadas peticiones desde la misma IP (60 por minuto): espera los segundos que indica Retry-After.</response>
    [HttpPost("logout")]
    [EnDemo(PermisoEnDemo.SinCupo)]
    [AllowAnonymous]
    [EnableRateLimiting(LimiteIntentos.PoliticaRenovacion)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> CerrarSesion(CancellationToken ct)
    {
        if (CookieSesion.Leer(Request) is { } refresh)
        {
            await auth.CerrarSesionAsync(refresh, ct);
        }

        CookieSesion.Borrar(Response);
        return NoContent();
    }

    /// <summary>Datos del usuario autenticado y las empresas a las que pertenece.</summary>
    /// <response code="200">Usuario actual.</response>
    /// <response code="401">Falta el token o no es válido.</response>
    [HttpGet("me")]
    [SirveSinAutorizacion]
    [ProducesResponseType<RespuestaMe>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Yo(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimsVitae.Sub), out var id))
        {
            return Unauthorized();
        }

        var usuario = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null)
        {
            return Unauthorized();
        }

        // Sin su autorización, solo quién es: lo mínimo para mostrarle el aviso.
        if (ExigirAutorizacion.EstaPendiente(HttpContext))
        {
            return Ok(new RespuestaMe(usuario.Id, usuario.Nombre, usuario.Correo, usuario.Rol, [], AutorizacionPendiente: true));
        }

        var empresas = await db.Membresias.AsNoTracking()
            .Where(m => m.UsuarioId == usuario.Id && m.Empresa.Activa)
            .OrderBy(m => m.Empresa.Nombre)
            .Select(m => new EmpresaDelUsuario(m.Empresa.Id, m.Empresa.Nombre, m.Empresa.Tipo))
            .ToListAsync(ct);

        return Ok(new RespuestaMe(usuario.Id, usuario.Nombre, usuario.Correo, usuario.Rol, empresas, AutorizacionPendiente: false));
    }
}
