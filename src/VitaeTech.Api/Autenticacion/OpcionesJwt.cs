using System.ComponentModel.DataAnnotations;

namespace VitaeTech.Api.Autenticacion;

/// <summary>Configuración del JWT. La clave llega SOLO por variable de entorno (Jwt__Clave) o user-secrets.</summary>
public sealed class OpcionesJwt
{
    public const string Seccion = "Jwt";

    [Required]
    public string Emisor { get; set; } = "vitae-tech";

    [Required]
    public string Audiencia { get; set; } = "vitae-tech-api";

    /// <summary>Clave HMAC-SHA256. Mínimo 32 caracteres.</summary>
    [Required, MinLength(32)]
    public string Clave { get; set; } = string.Empty;

    [Range(1, 120)]
    public int MinutosTokenAcceso { get; set; } = 15;

    [Range(1, 90)]
    public int DiasRefreshToken { get; set; } = 7;
}
