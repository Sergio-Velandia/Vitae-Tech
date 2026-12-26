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
            // Sin comparar la versión del usuario: iniciar sesión dos veces a la vez no es un conflicto.
            var nuevoHash = hasher.HashPassword(usuario, contrasena);
            await db.Usuarios.Where(u => u.Id == usuario.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.HashContrasena, nuevoHash), ct);
        }

        var respuesta = EmitirSesion(usuario);
        await db.SaveChangesAsync(ct);
        return respuesta;
    }

    /// <summary>
    /// Cuánto tiempo se puede repetir un refresh token recién rotado sin que cuente como robo: lo que tarda en volver a
    /// pedirse una respuesta que se perdió (recargar la página, mala señal). Ver docs/decisiones.md.
    /// </summary>
    public static readonly TimeSpan MargenReintento = TimeSpan.FromSeconds(10);

    private const string MotivoRotado = "rotado";

    /// <summary>
    /// Canjea un refresh token por su sucesor. El canje es atómico: las renovaciones de una persona hacen fila en
    /// PostgreSQL (<see cref="BloquearSesionesAsync"/>), así que solo una rota el token. Las que llegan con el mismo
    /// token dentro de <see cref="MargenReintento"/> reciben ese mismo sucesor, no otra sesión; después, es un robo.
    /// </summary>
    public async Task<SesionEmitida?> RenovarAsync(string refreshToken, CancellationToken ct)
    {
        if (await DuenoDeAsync(refreshToken, ct) is not { } usuarioId)
        {
            return null;
        }

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await BloquearSesionesAsync(usuarioId, ct);
        var sesion = await CanjearAsync(refreshToken, ct);
        // También cuando no hay sesión: las revocaciones por robo o por cuenta inactiva deben quedar guardadas.
        await transaccion.CommitAsync(ct);
        return sesion;
    }

    private async Task<SesionEmitida?> CanjearAsync(string refreshToken, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        if (await VigenteAsync(refreshToken, ahora, ct) is not { } vigente)
        {
            return null;
        }

        var (valor, guardado) = vigente;
        var esRepeticion = valor != refreshToken;
        if (guardado.RevocadoEn is not null)
        {
            // Uno revocado sin canjear es de un dispositivo al que ya se le cerró la sesión: solo vuelve a iniciarla.
            if (guardado.Gastado)
            {
                // Reuso de un token ya canjeado: alguien pudo robarlo.
                // Se revoca toda la cadena del usuario y ambos (atacante y víctima) deben volver a iniciar sesión.
                log.LogWarning("Reuso de refresh token detectado para el usuario {UsuarioId}; se revocan todas sus sesiones", guardado.UsuarioId);
                await RevocarTodosAsync(guardado.UsuarioId, "reuso_detectado", ct);
            }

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

        if (esRepeticion)
        {
            return Emitir(usuario, valor, guardado.ExpiraEn);
        }

        var valorNuevo = tokens.SucesorDe(valor);
        var nuevo = Guardar(usuario, ServicioTokens.Hashear(valorNuevo), tokens.VencimientoRefresh());
        guardado.RevocadoEn = ahora;
        guardado.ReemplazadoPorId = nuevo.Id;
        guardado.MotivoRevocacion = MotivoRotado;
        await db.SaveChangesAsync(ct);
        return Emitir(usuario, valorNuevo, nuevo.ExpiraEn);
    }

    /// <summary>
    /// Cierra la sesión de este refresh token: lo revoca si sigue activo. Si se acaba de rotar y la respuesta se perdió,
    /// revoca su sucesor, que es la sesión viva. Un token desconocido, vencido o ya revocado no hace nada; cerrar sesión
    /// no es una forma de detectar reusos, y responder igual en todos los casos no delata nada.
    /// </summary>
    public async Task CerrarSesionAsync(string refreshToken, CancellationToken ct)
    {
        if (await DuenoDeAsync(refreshToken, ct) is not { } usuarioId)
        {
            return;
        }

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await BloquearSesionesAsync(usuarioId, ct);
        var ahora = reloj.GetUtcNow();
        if (await VigenteAsync(refreshToken, ahora, ct) is { } vigente && vigente.Guardado.EstaActivo(ahora))
        {
            vigente.Guardado.RevocadoEn = ahora;
            vigente.Guardado.MotivoRevocacion = "cierre_de_sesion";
            await db.SaveChangesAsync(ct);
        }

        await transaccion.CommitAsync(ct);
    }

    /// <summary>
    /// Revoca todos los refresh tokens activos de un usuario (reuso, desactivación). Hace la misma fila que las
    /// renovaciones: sin ella, una renovación a medias dejaría vivo un sucesor que aún no se ve.
    /// </summary>
    public async Task RevocarTodosAsync(Guid usuarioId, string motivo, CancellationToken ct)
    {
        await using var transaccion = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        await BloquearSesionesAsync(usuarioId, ct);
        var ahora = reloj.GetUtcNow();
        await db.RefreshTokens
            .Where(r => r.UsuarioId == usuarioId && r.RevocadoEn == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.RevocadoEn, ahora)
                .SetProperty(r => r.MotivoRevocacion, motivo), ct);
        if (transaccion is not null)
        {
            await transaccion.CommitAsync(ct);
        }
    }

    private async Task<Guid?> DuenoDeAsync(string refreshToken, CancellationToken ct)
    {
        var hash = ServicioTokens.Hashear(refreshToken);
        return await db.RefreshTokens.Where(r => r.HashToken == hash).Select(r => (Guid?)r.UsuarioId).SingleOrDefaultAsync(ct);
    }

    /// <summary>
    /// Bloquea la fila del usuario hasta el final de la transacción. Lo que se lea después ya incluye lo que guardó quien
    /// iba adelante. NO KEY no estorba a los inserts que solo apuntan al usuario (eventos, inicios de sesión).
    /// </summary>
    private Task<int> BloquearSesionesAsync(Guid usuarioId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT 1 FROM usuario WHERE id = {usuarioId} FOR NO KEY UPDATE", ct);

    /// <summary>
    /// El token presentado o, si se rotó hace menos de <see cref="MargenReintento"/>, el último de su cadena.
    /// </summary>
    private async Task<(string Valor, RefreshToken Guardado)?> VigenteAsync(string valor, DateTimeOffset ahora, CancellationToken ct)
    {
        while (true)
        {
            var hash = ServicioTokens.Hashear(valor);
            var guardado = await db.RefreshTokens.SingleOrDefaultAsync(r => r.HashToken == hash, ct);
            if (guardado is null)
            {
                return null;
            }

            if (!guardado.Gastado || ahora - guardado.RevocadoEn > MargenReintento)
            {
                return (valor, guardado);
            }

            valor = tokens.SucesorDe(valor);
        }
    }

    public static string NormalizarCorreo(string correo) => correo.Trim().ToLowerInvariant();

    private SesionEmitida EmitirSesion(Usuario usuario)
    {
        var (valor, hash, expira) = tokens.CrearRefreshToken();
        Guardar(usuario, hash, expira);
        return Emitir(usuario, valor, expira);
    }

    private RefreshToken Guardar(Usuario usuario, string hash, DateTimeOffset expira)
    {
        var nuevo = new RefreshToken
        {
            UsuarioId = usuario.Id,
            HashToken = hash,
            CreadoEn = reloj.GetUtcNow(),
            ExpiraEn = expira,
        };
        db.RefreshTokens.Add(nuevo);
        return nuevo;
    }

    private SesionEmitida Emitir(Usuario usuario, string refreshToken, DateTimeOffset expiraRefresh)
    {
        var (tokenAcceso, expiraAcceso) = tokens.CrearTokenAcceso(usuario);
        return new SesionEmitida(new RespuestaTokens(tokenAcceso, expiraAcceso, expiraRefresh), refreshToken);
    }
}
