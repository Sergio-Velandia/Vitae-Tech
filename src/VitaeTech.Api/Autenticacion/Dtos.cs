using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Autenticacion;

/// <summary>Credenciales para iniciar sesión.</summary>
/// <param name="Correo" example="tecnico@ejemplo.com">Correo del usuario.</param>
/// <param name="Contrasena" example="tu-contraseña">Contraseña.</param>
public sealed record SolicitudLogin(
    [Required, EmailAddress, MaxLength(254)] string Correo,
    [Required, MaxLength(200)] string Contrasena)
{
    /// <summary>Sin el contenido: ASP.NET escribe los argumentos de cada acción en su registro detallado.</summary>
    public override string ToString() => nameof(SolicitudLogin);
}

/// <summary>
/// Token de acceso de una sesión. El refresh token no va aquí: llega en la cookie HttpOnly <c>vitae_sesion</c>, que el
/// JavaScript de la página no puede leer.
/// </summary>
/// <param name="TokenAcceso">JWT para la cabecera <c>Authorization: Bearer</c>. Guárdalo solo en memoria.</param>
/// <param name="ExpiraEn">Vencimiento del token de acceso (UTC). Antes de esa hora, renueva con <c>POST /api/auth/refresh</c>.</param>
/// <param name="RefreshExpiraEn">Vencimiento de la sesión (UTC): después hay que iniciar sesión de nuevo.</param>
public sealed record RespuestaTokens(
    string TokenAcceso,
    DateTimeOffset ExpiraEn,
    DateTimeOffset RefreshExpiraEn)
{
    /// <example>Bearer</example>
    public string TipoToken => "Bearer";
}

/// <summary>Una sesión recién emitida: lo que va en el cuerpo y el refresh token que va en la cookie.</summary>
public sealed record SesionEmitida(RespuestaTokens Respuesta, string RefreshToken);

/// <summary>Empresa a la que pertenece el usuario.</summary>
public sealed record EmpresaDelUsuario(Guid Id, string Nombre, TipoEmpresa Tipo);

/// <summary>Usuario autenticado y sus empresas (vacío para el admin, que no pertenece a ninguna).</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Nombre">Nombre completo.</param>
/// <param name="Correo">Correo de inicio de sesión.</param>
/// <param name="Rol">"admin" o "cliente".</param>
/// <param name="Empresas">Sus empresas activas. Vacío mientras falte su autorización.</param>
/// <param name="AutorizacionPendiente">
/// true si le falta autorizar el tratamiento de sus datos: hasta entonces, las demás rutas responden 403.
/// </param>
public sealed record RespuestaMe(
    Guid Id, string Nombre, string Correo, Rol Rol, IReadOnlyList<EmpresaDelUsuario> Empresas, bool AutorizacionPendiente);
