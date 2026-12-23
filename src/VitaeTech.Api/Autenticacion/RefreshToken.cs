namespace VitaeTech.Api.Autenticacion;

/// <summary>
/// Refresh token guardado como hash (nunca en claro). Cada uso lo rota: se revoca y se emite uno nuevo
/// que queda enlazado en <see cref="ReemplazadoPorId"/>. Reusar uno ya rotado revoca todos los del usuario, salvo en los
/// segundos de <see cref="ServicioAutenticacion.MargenReintento"/>, en los que devuelve su mismo sucesor. Uno que se
/// revocó sin canjearse (se cerró su sesión) solo deja de servir.
/// </summary>
public class RefreshToken
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; set; }

    /// <summary>SHA-256 del token en hexadecimal.</summary>
    public required string HashToken { get; set; }

    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset ExpiraEn { get; set; }
    public DateTimeOffset? RevocadoEn { get; set; }
    public Guid? ReemplazadoPorId { get; set; }
    public string? MotivoRevocacion { get; set; }

    /// <summary>
    /// Gastado: ya se canjeó por otro, así que nadie debería volver a presentarlo. Uno revocado, en cambio, murió al cerrarse
    /// la sesión, y el dispositivo que lo guarda no tiene cómo saberlo.
    /// </summary>
    public bool Gastado => ReemplazadoPorId is not null;

    public bool EstaActivo(DateTimeOffset ahora) => RevocadoEn is null && ExpiraEn > ahora;
}
