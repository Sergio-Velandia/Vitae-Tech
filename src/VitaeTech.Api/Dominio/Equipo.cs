namespace VitaeTech.Api.Dominio;

/// <summary>Equipo de cómputo de una empresa, identificado por su código VT (el del QR).</summary>
public class Equipo
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid EmpresaId { get; set; }
    public required string CodigoQr { get; set; }
    public TipoEquipo Tipo { get; set; }
    public required string Marca { get; set; }
    public required string Modelo { get; set; }

    /// <summary>Serial del fabricante. Si no tiene uno visible, se usa <see cref="CodigoInterno"/>; al menos uno es obligatorio para activarlo.</summary>
    public string? Serial { get; set; }

    /// <summary>Código que le pone el técnico o la empresa cuando el equipo no tiene serial visible.</summary>
    public string? CodigoInterno { get; set; }

    public EstadoEquipo Estado { get; set; } = EstadoEquipo.Pendiente;

    /// <summary>Id del usuario que registró el equipo.</summary>
    public Guid RegistradoPor { get; set; }

    public DateTimeOffset RegistradoEn { get; set; }

    public Empresa Empresa { get; set; } = null!;

    /// <summary>Ficha técnica (1 a 1). La completa el técnico al confirmar: un pendiente del cliente todavía no la tiene.</summary>
    public FichaTecnica? Ficha { get; set; }

    /// <summary>Línea de vida: los eventos del equipo. Ninguno se borra.</summary>
    public ICollection<Evento> Eventos { get; } = [];

    /// <summary>Control de concurrencia (columna de sistema xmin de PostgreSQL): evita dos revisiones a la vez.</summary>
    public uint Version { get; set; }
}
