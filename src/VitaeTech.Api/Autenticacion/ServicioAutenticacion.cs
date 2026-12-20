using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Autenticacion;

/// <summary>Inicio de sesión y renovación de sesión con rotación de refresh tokens.</summary>
public sealed class ServicioAutenticacion(
    VitaeDbContext db,
    ServicioTokens tokens,
    IPasswordHasher<Usuario> hasher,
    TimeProvider reloj,
    ILogger<ServicioAutenticacion> log)
{
    // Hash de una contraseña que nadie conoce. Se verifica contra él cuando el correo no existe,
    // para que la respuesta tarde lo mismo y no delate qué correos están registrados.
    private static readonly Lazy<string> _hashSenuelo = new(() =>
        new PasswordHasher<Usuario>().HashPassword(null!, Guid.NewGuid().ToString("N")));

    public async Task<SesionEmitida?> IniciarSesionAsync(string correo, string contrasena, CancellationToken ct)
    {
        var correoNormalizado = NormalizarCorreo(correo);
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Correo == correoNormalizado, ct);

        // Un usuario invitado que aún no define su contraseña no tiene hash: se trata igual que un correo
        // inexistente (mismo tiempo de respuesta, mismo 401).
        if (usuario is null || usuario.HashContrasena.Length == 0)
        {
            hasher.VerifyHashedPassword(null!, _hashSenuelo.Value, contrasena);
            return null;
        }

        var resultado = hasher.VerifyHashedPassword(usuario, usuario.HashContrasena, contrasena);
        if (resultado == PasswordVerificationResult.Failed || !usuario.PuedeIniciarSesion)
        {
            return null;
        }

        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
        {
            usuario.HashContrasena = hasher.HashPassword(usuario, contrasena);
        }

        var respuesta = EmitirSesion(usuario);
        await db.SaveChangesAsync(ct);
        return respuesta;
    }

    public async Task<SesionEmitida?> RenovarAsync(string refreshToken, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var hash = ServicioTokens.Hashear(refreshToken);
        var guardado = await db.RefreshTokens.SingleOrDefaultAsync(r => r.HashToken == hash, ct);
        if (guardado is null)
        {
            return null;
        }

        if (guardado.RevocadoEn is not null)
        {
            // Reuso de un token ya rotado o revocado: alguien pudo robarlo.
            // Se revoca toda la cadena del usuario y ambos (atacante y víctima) deben volver a iniciar sesión.
            log.LogWarning("Reuso de refresh token detectado para el usuario {UsuarioId}; se revocan todas sus sesiones", guardado.UsuarioId);
            await RevocarTodosAsync(guardado.UsuarioId, "reuso_detectado", ct);
            return null;
        }

        if (guardado.ExpiraEn <= ahora)
        {
            return null;
        }

        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Id == guardado.UsuarioId, ct);
        if (usuario is null || !usuario.PuedeIniciarSesion)
        {
            await RevocarTodosAsync(guardado.UsuarioId, "usuario_inactivo", ct);
            return null;
        }

        var respuesta = EmitirSesion(usuario, out var nuevo);
        guardado.RevocadoEn = ahora;
        guardado.ReemplazadoPorId = nuevo.Id;
        guardado.MotivoRevocacion = "rotado";
        await db.SaveChangesAsync(ct);
        return respuesta;
    }

    /// <summary>
    /// Cierra la sesión de este refresh token: lo revoca si sigue activo. Un token desconocido, vencido o ya revocado
    /// no hace nada; cerrar sesión no es una forma de detectar reusos, y responder igual en todos los casos no delata
    /// nada.
    /// </summary>
    public async Task CerrarSesionAsync(string refreshToken, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        var hash = ServicioTokens.Hashear(refreshToken);
        await db.RefreshTokens
            .Where(r => r.HashToken == hash && r.RevocadoEn == null && r.ExpiraEn > ahora)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.RevocadoEn, ahora)
                .SetProperty(r => r.MotivoRevocacion, "cierre_de_sesion"), ct);
    }

    /// <summary>Revoca todos los refresh tokens activos de un usuario (reuso, desactivación).</summary>
    public async Task RevocarTodosAsync(Guid usuarioId, string motivo, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        await db.RefreshTokens
            .Where(r => r.UsuarioId == usuarioId && r.RevocadoEn == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.RevocadoEn, ahora)
                .SetProperty(r => r.MotivoRevocacion, motivo), ct);
    }

    public static string NormalizarCorreo(string correo) => correo.Trim().ToLowerInvariant();

    private SesionEmitida EmitirSesion(Usuario usuario) => EmitirSesion(usuario, out _);

    private SesionEmitida EmitirSesion(Usuario usuario, out RefreshToken nuevo)
    {
        var (tokenAcceso, expiraAcceso) = tokens.CrearTokenAcceso(usuario);
        var (valor, hash, expiraRefresh) = tokens.CrearRefreshToken();
        nuevo = new RefreshToken
        {
            UsuarioId = usuario.Id,
            HashToken = hash,
            CreadoEn = reloj.GetUtcNow(),
            ExpiraEn = expiraRefresh,
        };
        db.RefreshTokens.Add(nuevo);
        return new SesionEmitida(new RespuestaTokens(tokenAcceso, expiraAcceso, expiraRefresh), valor);
    }
}
