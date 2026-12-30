namespace VitaeTech.Api.Dominio;

/// <summary>Evidencia adjunta a un servicio (RF-11): resultado de una herramienta, foto o captura. La ve el cliente.</summary>
public class Evidencia
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ServicioId { get; set; }
    public TipoEvidencia Tipo { get; set; }
    public string? Descripcion { get; set; }
    public Guid AdjuntoId { get; set; }
    public DateTimeOffset Fecha { get; set; }
    public Guid AutorId { get; set; }

    public Servicio Servicio { get; set; } = null!;
    public Adjunto Adjunto { get; set; } = null!;
}

/// <summary>
/// Un archivo guardado en PostgreSQL (ver docs/decisiones.md). Pertenece a un equipo y a la empresa que lo tenía.
/// Lo usan las evidencias y la foto de la ficha. Ningún adjunto se borra.
/// </summary>
public class Adjunto
{
    public const string Jpeg = "image/jpeg";
    public const string Png = "image/png";
    public const string Pdf = "application/pdf";
    public const string Texto = "text/plain";
    public const string Brotli = "br";

    public static readonly string[] TiposPermitidos = [Jpeg, Png, Pdf, Texto];

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid EquipoId { get; set; }

    /// <summary>La empresa del servicio que documenta o, si es la foto, la que tenía el equipo al subirla.</summary>
    public required Guid EmpresaId { get; init; }

    /// <summary>Tipo validado por la API a partir del contenido, nunca el que dice el navegador.</summary>
    public required string TipoContenido { get; set; }

    /// <summary>"br" si el contenido va comprimido con Brotli (solo texto); nulo si va tal cual.</summary>
    public string? Codificacion { get; set; }

    /// <summary>Bytes del archivo tal como se entrega (antes de comprimirlo, si se comprime).</summary>
    public int TamanoOriginal { get; set; }

    /// <summary>Bytes de <see cref="Contenido"/>.</summary>
    public int TamanoGuardado { get; set; }

    /// <summary>SHA-256 de lo guardado, para comprobar que el archivo no se dañó.</summary>
    public required byte[] Sha256 { get; set; }

    public required byte[] Contenido { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
    public Guid AutorId { get; set; }

    public Equipo Equipo { get; set; } = null!;
}
