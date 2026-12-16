using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;

namespace VitaeTech.Api.Autenticacion;

/// <summary>Inicio de sesión, renovación de sesión y datos del usuario actual.</summary>
[ApiController]
[Route("api/auth")]
[Tags("Autenticación")]
[Produces("application/json")]
public sealed class AutenticacionController(ServicioAutenticacion auth, VitaeDbContext db) : ControllerBase
{
    private const string MensajeCredenciales = "El correo o la contraseña no son correctos.";

    /// <summary>Inicia sesión con correo y contraseña.</summary>
    /// <remarks>
    /// Devuelve un token de acceso (15 min) y un refresh token (7 días).
    /// Si el correo no existe, la contraseña es incorrecta o la cuenta está inactiva,
    /// la respuesta es siempre la misma: 401 con el mismo mensaje.
    /// </remarks>
    /// <response code="200">Sesión iniciada.</response>
    /// <response code="401">Credenciales no válidas.</response>
    /// <response code="429">Demasiados intentos desde la misma IP: espera los segundos que indica Retry-After.</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(LimiteIntentos.Politica)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<RespuestaTokens>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> IniciarSesion(SolicitudLogin solicitud, CancellationToken ct)
    {
        var respuesta = await auth.IniciarSesionAsync(solicitud.Correo, solicitud.Contrasena, ct);
        return respuesta is null
            ? Problem(title: "Credenciales no válidas", detail: MensajeCredenciales, statusCode: StatusCodes.Status401Unauthorized)
            : Ok(respuesta);
    }

    /// <summary>Renueva la sesión con un refresh token.</summary>
    /// <remarks>
    /// El refresh token usado se invalida y se entrega uno nuevo (rotación).
    /// Si se presenta un refresh token que ya fue usado, se revocan TODAS las sesiones del usuario.
    /// </remarks>
    /// <response code="200">Sesión renovada.</response>
    /// <response code="401">Refresh token no válido, vencido o reusado.</response>
    /// <response code="429">Demasiados intentos desde la misma IP: espera los segundos que indica Retry-After.</response>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(LimiteIntentos.Politica)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<RespuestaTokens>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Renovar(SolicitudRenovacion solicitud, CancellationToken ct)
    {
        var respuesta = await auth.RenovarAsync(solicitud.RefreshToken, ct);
        return respuesta is null
            ? Problem(title: "Sesión no válida", detail: "Inicia sesión de nuevo.", statusCode: StatusCodes.Status401Unauthorized)
            : Ok(respuesta);
    }

    /// <summary>Datos del usuario autenticado y las empresas a las que pertenece.</summary>
    /// <response code="200">Usuario actual.</response>
    /// <response code="401">Falta el token o no es válido.</response>
    [HttpGet("me")]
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

        var empresas = await db.Membresias.AsNoTracking()
            .Where(m => m.UsuarioId == usuario.Id && m.Empresa.Activa)
            .OrderBy(m => m.Empresa.Nombre)
            .Select(m => new EmpresaDelUsuario(m.Empresa.Id, m.Empresa.Nombre, m.Empresa.Tipo))
            .ToListAsync(ct);

        return Ok(new RespuestaMe(usuario.Id, usuario.Nombre, usuario.Correo, usuario.Rol, empresas));
    }
}
