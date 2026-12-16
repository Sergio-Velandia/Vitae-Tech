namespace VitaeTech.Api.Usuarios;

/// <summary>
/// Enlace para que un usuario defina su contraseña (RF-04). Se guarda solo el hash del token, nunca el token.
/// Sirve una sola vez, vence, y generar uno nuevo anula los anteriores del mismo usuario.
/// </summary>
public class Invitacion
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; set; }

    /// <summary>SHA-256 del token en hexadecimal.</summary>
    public required string HashToken { get; set; }

    /// <summary>Admin que generó el enlace.</summary>
    public Guid CreadaPor { get; set; }

    public DateTimeOffset CreadaEn { get; set; }
    public DateTimeOffset ExpiraEn { get; set; }

    /// <summary>Cuándo se usó para definir la contraseña.</summary>
    public DateTimeOffset? UsadaEn { get; set; }

    /// <summary>Cuándo quedó sin efecto porque se generó un enlace más nuevo.</summary>
    public DateTimeOffset? AnuladaEn { get; set; }
}
