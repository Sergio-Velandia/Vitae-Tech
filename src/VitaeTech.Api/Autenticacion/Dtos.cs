using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Autenticacion;

/// <summary>Credenciales para iniciar sesión.</summary>
/// <param name="Correo" example="tecnico@ejemplo.com">Correo del usuario.</param>
/// <param name="Contrasena" example="tu-contraseña">Contraseña.</param>
public sealed record SolicitudLogin(
    [property: Required, EmailAddress, MaxLength(254)] string Correo,
    [property: Required, MaxLength(200)] string Contrasena);

/// <summary>Refresh token recibido en el último inicio de sesión o renovación.</summary>
/// <param name="RefreshToken" example="q8Zr4Yt0...">Valor en claro del refresh token. Solo sirve una vez.</param>
public sealed record SolicitudRenovacion([property: Required, MaxLength(200)] string RefreshToken);

/// <summary>Par de tokens de una sesión.</summary>
/// <param name="TokenAcceso">JWT para la cabecera <c>Authorization: Bearer</c>.</param>
/// <param name="ExpiraEn">Vencimiento del token de acceso (UTC).</param>
/// <param name="RefreshToken">Token para renovar la sesión. Se rota en cada uso.</param>
/// <param name="RefreshExpiraEn">Vencimiento del refresh token (UTC).</param>
public sealed record RespuestaTokens(
    string TokenAcceso,
    DateTimeOffset ExpiraEn,
    string RefreshToken,
    DateTimeOffset RefreshExpiraEn)
{
    /// <example>Bearer</example>
    public string TipoToken => "Bearer";
}

/// <summary>Empresa a la que pertenece el usuario.</summary>
public sealed record EmpresaDelUsuario(Guid Id, string Nombre, TipoEmpresa Tipo);

/// <summary>Usuario autenticado y sus empresas (vacío para el admin, que no pertenece a ninguna).</summary>
public sealed record RespuestaMe(Guid Id, string Nombre, string Correo, Rol Rol, IReadOnlyList<EmpresaDelUsuario> Empresas);
