using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Usuarios;

/// <summary>Usuario visto por el admin.</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Nombre" example="Laura Gómez (ficticia)">Nombre completo.</param>
/// <param name="Correo" example="laura@trebol.example">Correo de inicio de sesión (único).</param>
/// <param name="Rol" example="cliente">"admin" o "cliente".</param>
/// <param name="Activo" example="true">Si es false, no puede iniciar sesión.</param>
/// <param name="DatosBorradosEn">Fecha de borrado de datos personales; null si no aplica.</param>
/// <param name="EmpresaIds">Empresas a las que pertenece (solo clientes).</param>
public sealed record UsuarioDto(
    Guid Id, string Nombre, string Correo, Rol Rol, bool Activo, DateTimeOffset? DatosBorradosEn, IReadOnlyList<Guid> EmpresaIds);

/// <summary>Datos para crear un usuario. No hay registro público: solo el admin crea cuentas.</summary>
/// <param name="Nombre" example="Laura Gómez (ficticia)">Nombre completo.</param>
/// <param name="Correo" example="laura@trebol.example">Correo de inicio de sesión (único).</param>
/// <param name="Contrasena" example="una-clave-larga-de-ejemplo">Contraseña inicial, mínimo 12 caracteres.</param>
/// <param name="Rol" example="cliente">"admin" o "cliente". Por defecto, "cliente".</param>
public sealed record CrearUsuario(
    [property: Required, StringLength(200, MinimumLength = 2)] string Nombre,
    [property: Required, EmailAddress, MaxLength(254)] string Correo,
    [property: Required, StringLength(200, MinimumLength = 12)] string Contrasena,
    Rol Rol = Rol.Cliente);

/// <summary>Datos para actualizar un usuario. El rol no se cambia.</summary>
/// <param name="Nombre" example="Laura Gómez Ruiz (ficticia)">Nombre completo.</param>
/// <param name="Correo" example="laura@trebol.example">Correo de inicio de sesión (único).</param>
/// <param name="Activo" example="true">Activo o inactivo. Al desactivar se cierran sus sesiones.</param>
/// <param name="NuevaContrasena" example="otra-clave-larga-de-ejemplo">Opcional: nueva contraseña (mínimo 12). Cierra sus sesiones.</param>
public sealed record ActualizarUsuario(
    [property: Required, StringLength(200, MinimumLength = 2)] string Nombre,
    [property: Required, EmailAddress, MaxLength(254)] string Correo,
    [property: Required] bool? Activo,
    [property: StringLength(200, MinimumLength = 12)] string? NuevaContrasena);
