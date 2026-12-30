using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Privacidad;

namespace VitaeTech.Api.Usuarios;

/// <summary>El usuario invitado define su contraseña con el enlace que le compartió el técnico (RF-04).</summary>
[ApiController]
[Route("api/invitaciones")]
[Tags("Autenticación")]
[Produces("application/json")]
public sealed class InvitacionesController(
    VitaeDbContext db,
    IPasswordHasher<Usuario> hasher,
    ServicioAutenticacion auth,
    ServicioAutorizaciones autorizaciones,
    TimeProvider reloj) : ControllerBase
{
    /// <summary>Dice si un enlace sirve y si hay que autorizar el tratamiento de datos al usarlo. No lo gasta.</summary>
    /// <remarks>No dice de quién es. Un enlace que no sirve responde lo mismo que al aceptarlo: 400.</remarks>
    /// <response code="400">Enlace no válido.</response>
    /// <response code="429">Demasiadas consultas desde la misma IP (60 por minuto): espera los segundos que indica Retry-After.</response>
    [HttpPost("consulta")]
    [EnDemo(PermisoEnDemo.Bloqueada)]
    [AllowAnonymous]
    [EnableRateLimiting(LimiteIntentos.PoliticaRenovacion)]
    [ProducesResponseType<InvitacionConsultada>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Consultar(ConsultarInvitacion datos, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var hash = ServicioTokens.Hashear(datos.Token);
        var usuario = await db.Usuarios.AsNoTracking()
            .Where(u => db.Invitaciones.Any(i => i.UsuarioId == u.Id && i.HashToken == hash && i.UsadaEn == null && i.AnuladaEn == null && i.ExpiraEn > ahora))
            .SingleOrDefaultAsync(ct);
        return usuario is not { PuedeIniciarSesion: true }
            ? EnlaceNoValido()
            : Ok(new InvitacionConsultada(await autorizaciones.PendienteAsync(usuario.Id, usuario.Rol, ct)));
    }

    /// <summary>Define la contraseña con un enlace de invitación.</summary>
    /// <remarks>
    /// El token es el valor que va después de <c>#token=</c> en el enlace. Sirve una sola vez. Si ya se usó, venció,
    /// fue reemplazado por un enlace más nuevo o no existe, la respuesta es siempre la misma: 400.
    /// Al definir la contraseña se cierran las sesiones abiertas del usuario. Después, inicia sesión con tu correo.
    /// Si a la persona le falta autorizar el tratamiento de sus datos (POST /api/invitaciones/consulta lo dice), debe enviar
    /// <c>versionAviso</c> y <c>acepto</c>.
    /// </remarks>
    /// <response code="204">Contraseña definida.</response>
    /// <response code="400">Enlace no válido, contraseña corta o fácil de adivinar (dice por qué), o falta la autorización.</response>
    /// <response code="409">El aviso de privacidad cambió en algo importante mientras lo leía (<c>codigo: aviso_cambio</c>).</response>
    /// <response code="429">Demasiados intentos desde la misma IP (5 por minuto): espera los segundos que indica Retry-After.</response>
    [HttpPost("aceptar")]
    [EnDemo(PermisoEnDemo.Bloqueada)]
    [AllowAnonymous]
    [EnableRateLimiting(LimiteIntentos.PoliticaInvitacion)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Aceptar(AceptarInvitacion datos, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var hash = ServicioTokens.Hashear(datos.Token);
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);

        // Marcar y comprobar en un solo UPDATE: si dos peticiones usan el mismo enlace a la vez, solo una lo marca.
        var marcadas = await db.Invitaciones
            .Where(i => i.HashToken == hash && i.UsadaEn == null && i.AnuladaEn == null && i.ExpiraEn > ahora)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.UsadaEn, ahora), ct);
        if (marcadas == 0)
        {
            return EnlaceNoValido();
        }

        var usuarioId = await db.Invitaciones.Where(i => i.HashToken == hash).Select(i => i.UsuarioId).SingleAsync(ct);
        var usuario = await db.Usuarios.SingleAsync(u => u.Id == usuarioId, ct);
        if (!usuario.PuedeIniciarSesion)
        {
            // Sin commit: el enlace no queda marcado como usado.
            return EnlaceNoValido();
        }

        // Tampoco hay commit si la contraseña no sirve o falta la autorización: el enlace sigue sirviendo.
        if (PoliticaContrasena.Revisar(datos.Contrasena, usuario.Nombre, usuario.Correo) is { } falla)
        {
            ModelState.AddModelError(nameof(datos.Contrasena), falla);
            return ValidationProblem(ModelState);
        }

        if (await autorizaciones.PendienteAsync(usuario.Id, usuario.Rol, ct))
        {
            if (!datos.Acepto || datos.VersionAviso is not { } version)
            {
                ModelState.AddModelError(nameof(datos.Acepto), Mensajes.FaltaCasilla);
                return ValidationProblem(ModelState);
            }

            if (!await autorizaciones.SirveAsync(version, ct))
            {
                return this.AvisoCambio();
            }

            await autorizaciones.RegistrarAsync(usuario.Id, version, MedioAutorizacion.Invitacion, ct);
        }

        // Solo la contraseña y sin comparar la versión: si el técnico edita la cuenta a la vez, el enlace no debe fallar.
        var nuevoHash = hasher.HashPassword(usuario, datos.Contrasena);
        await db.Usuarios.Where(u => u.Id == usuarioId).ExecuteUpdateAsync(s => s.SetProperty(u => u.HashContrasena, nuevoHash), ct);
        await auth.RevocarTodosAsync(usuario.Id, "contrasena_por_invitacion", ct);
        await transaccion.CommitAsync(ct);
        return NoContent();
    }

    private ActionResult EnlaceNoValido()
    {
        ModelState.AddModelError(nameof(AceptarInvitacion.Token),
            "El enlace de invitación no es válido o ya venció. Pide al técnico un enlace nuevo.");
        return ValidationProblem(ModelState);
    }
}
