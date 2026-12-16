namespace VitaeTech.Api.Dominio;

/// <summary>Equipo de cómputo de una empresa, identificado por su código QR.</summary>
public class Equipo
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; set; }
    public required string CodigoQr { get; set; }
    public required string Tipo { get; set; }
    public required string Marca { get; set; }
    public required string Modelo { get; set; }
    public required string Serial { get; set; }
    public EstadoEquipo Estado { get; set; } = EstadoEquipo.Pendiente;

    /// <summary>Id del usuario (admin) que registró el equipo.</summary>
    public Guid RegistradoPor { get; set; }

    public DateTimeOffset RegistradoEn { get; set; }

    public Empresa Empresa { get; set; } = null!;
}
