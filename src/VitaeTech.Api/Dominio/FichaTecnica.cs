namespace VitaeTech.Api.Dominio;

/// <summary>
/// Ficha técnica de un equipo (1 a 1). Describe el equipo; lo que busca el cliente va en cada servicio.
/// Nunca guarda claves de licencia ni contraseñas: las licencias son solo "al día" o no.
/// </summary>
public class FichaTecnica
{
    public Guid EquipoId { get; set; }

    // Hardware (obligatorio).
    public required string Procesador { get; set; }
    public int RamGb { get; set; }
    public TipoAlmacenamiento AlmacenamientoTipo { get; set; }
    public int AlmacenamientoGb { get; set; }

    // Software (obligatorio).
    public required string SistemaOperativo { get; set; }
    public required string VersionSo { get; set; }

    // Uso (obligatorio).
    public required string UsoPrincipal { get; set; }

    /// <summary>Área o cargo al que está asignado. Se recomienda no escribir nombres de personas (Ley 1581).</summary>
    public required string AsignadoA { get; set; }

    // Opcionales.
    public DateOnly? FechaCompra { get; set; }
    public DateOnly? GarantiaHasta { get; set; }
    public string? PlacaBase { get; set; }
    public string? Grafica { get; set; }
    public string? Fuente { get; set; }
    public string? Red { get; set; }
    public string? Perifericos { get; set; }
    public EstadoFisico? EstadoFisico { get; set; }
    public string? SoftwarePrincipal { get; set; }
    public string? Antivirus { get; set; }
    public bool? LicenciasAlDia { get; set; }
    public string? Ubicacion { get; set; }
    public string? HorarioUso { get; set; }

    /// <summary>Foto del equipo (opcional). Cambiarla deja la anterior guardada: ningún adjunto se borra.</summary>
    public Guid? FotoAdjuntoId { get; set; }

    public Equipo Equipo { get; set; } = null!;
}
