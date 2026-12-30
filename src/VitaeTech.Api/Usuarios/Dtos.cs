using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Privacidad;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Usuarios;

/// <summary>Usuario visto por el admin.</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Nombre" example="Laura Gómez (ficticia)">Nombre completo.</param>
/// <param name="Correo" example="laura@trebol.example">Correo de inicio de sesión (único).</param>
/// <param name="Rol" example="cliente">"admin" o "cliente".</param>
/// <param name="Activo" example="true">Si es false, no puede iniciar sesión.</param>
/// <param name="DatosBorradosEn">Fecha de borrado de datos personales; null si no aplica.</param>
/// <param name="EmpresaIds">Empresas a las que pertenece (solo clientes).</param>
/// <param name="TieneContrasena" example="true">Si es false, aún no ha definido su contraseña: genera un enlace de invitación.</param>
/// <param name="Autorizaciones">Constancias de autorización del tratamiento de datos, de la más reciente a la más antigua.</param>
/// <param name="Version" example="1042">Cambia cada vez que cambia la cuenta. Se devuelve al actualizarla.</param>
public sealed record UsuarioDto(
    Guid Id, string Nombre, string Correo, Rol Rol, bool Activo, DateTimeOffset? DatosBorradosEn, IReadOnlyList<Guid> EmpresaIds,
    bool TieneContrasena, IReadOnlyList<AutorizacionDto> Autorizaciones, uint Version);

/// <summary>Datos para crear un usuario. No hay registro público: solo el admin crea cuentas.</summary>
/// <param name="Nombre" example="Laura Gómez (ficticia)">Nombre completo.</param>
/// <param name="Correo" example="laura@trebol.example">Correo de inicio de sesión (único).</param>
/// <param name="Contrasena" example="tres loros verdes cantan">
/// Opcional: contraseña inicial, mínimo 12 caracteres y sin nada fácil de adivinar. Si no la envías, el usuario no puede entrar hasta que defina
/// la suya con un enlace de invitación (POST /api/usuarios/{id}/invitacion).
/// </param>
/// <param name="Rol" example="cliente">"admin" o "cliente". Por defecto, "cliente".</param>
/// <param name="PersonaAutorizo" example="true">
/// Obligatorio en un cliente: el técnico declara que la persona le autorizó usar su nombre y su correo. Queda guardado con ese medio.
/// </param>
public sealed record CrearUsuario(
    [Required, StringLength(200, MinimumLength = 2)] string Nombre,
    [Required, EmailAddress, MaxLength(254)] string Correo,
    [StringLength(PoliticaContrasena.Maximo, MinimumLength = PoliticaContrasena.Minimo)] string? Contrasena,
    Rol Rol = Rol.Cliente,
    bool PersonaAutorizo = false)
{
    /// <summary>Sin el contenido: ASP.NET escribe los argumentos de cada acción en su registro detallado.</summary>
    public override string ToString() => nameof(CrearUsuario);
}

/// <summary>Datos para actualizar un usuario. El rol no se cambia.</summary>
/// <param name="Nombre" example="Laura Gómez Ruiz (ficticia)">Nombre completo.</param>
/// <param name="Correo" example="laura@trebol.example">Correo de inicio de sesión (único).</param>
/// <param name="Activo" example="true">Activo o inactivo. Al desactivar se cierran sus sesiones.</param>
/// <param name="NuevaContrasena" example="una jirafa toma limonada">Opcional: nueva contraseña, con la misma regla que al crear. Cierra sus sesiones.</param>
/// <param name="Version" example="1042">La que se estaba viendo. Si ya no es la vigente, 409.</param>
public sealed record ActualizarUsuario(
    [Required, StringLength(200, MinimumLength = 2)] string Nombre,
    [Required, EmailAddress, MaxLength(254)] string Correo,
    [Required] bool? Activo,
    [StringLength(PoliticaContrasena.Maximo, MinimumLength = PoliticaContrasena.Minimo)] string? NuevaContrasena,
    [Required(ErrorMessage = VersionDesactualizada.Falta)] uint? Version)
{
    /// <summary>Sin el contenido: ASP.NET escribe los argumentos de cada acción en su registro detallado.</summary>
    public override string ToString() => nameof(ActualizarUsuario);
}

/// <summary>Enlace de invitación recién generado. Cópialo y compártelo con el usuario: no se vuelve a mostrar.</summary>
/// <param name="Enlace" example="https://app.vitaetech.example/invitacion#token=q8Zr4Yt0...">Enlace de un solo uso.</param>
/// <param name="ExpiraEn">Vencimiento del enlace (UTC).</param>
public sealed record InvitacionDto(string Enlace, DateTimeOffset ExpiraEn);

/// <summary>Contraseña nueva con el token del enlace de invitación.</summary>
/// <param name="Token" example="q8Zr4Yt0...">Valor que va después de "#token=" en el enlace.</param>
/// <param name="Contrasena" example="tres loros verdes cantan">Contraseña nueva, mínimo 12 caracteres y sin nada fácil de adivinar: ni el nombre, ni el correo, ni secuencias.</param>
/// <param name="VersionAviso" example="1">La versión del aviso de privacidad que la persona leyó. Solo si falta su autorización.</param>
/// <param name="Acepto" example="true">Si autoriza el tratamiento de sus datos. Obligatorio solo si falta su autorización.</param>
public sealed record AceptarInvitacion(
    [Required(ErrorMessage = "Falta el token del enlace."), MaxLength(200)] string Token,
    [Required(ErrorMessage = "Escribe tu contraseña."), StringLength(PoliticaContrasena.Maximo, MinimumLength = PoliticaContrasena.Minimo, ErrorMessage = PoliticaContrasena.Corta)] string Contrasena,
    int? VersionAviso = null,
    bool Acepto = false)
{
    /// <summary>Sin el contenido: ASP.NET escribe los argumentos de cada acción en su registro detallado.</summary>
    public override string ToString() => nameof(AceptarInvitacion);
}

/// <summary>El token de un enlace de invitación.</summary>
/// <param name="Token" example="q8Zr4Yt0...">Valor que va después de "#token=" en el enlace.</param>
public sealed record ConsultarInvitacion([Required(ErrorMessage = "Falta el token del enlace."), MaxLength(200)] string Token)
{
    /// <summary>Sin el contenido: ASP.NET escribe los argumentos de cada acción en su registro detallado.</summary>
    public override string ToString() => nameof(ConsultarInvitacion);
}

/// <summary>Qué hace falta para usar un enlace de invitación.</summary>
/// <param name="PideAutorizacion" example="true">Si la persona debe autorizar el tratamiento de sus datos al crear la contraseña.</param>
public sealed record InvitacionConsultada(bool PideAutorizacion);
