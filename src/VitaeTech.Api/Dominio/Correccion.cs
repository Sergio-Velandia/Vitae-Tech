namespace VitaeTech.Api.Dominio;

/// <summary>
/// Detalle de un <see cref="EventoCorreccion"/> (RF-13). El registro corregido no cambia: aquí quedan la versión anterior,
/// la nueva y el motivo. El historial muestra la versión vigente marcada como corregida.
/// </summary>
public class Correccion
{
    public Guid EventoId { get; set; }
    public ObjetivoCorreccion Objetivo { get; set; }

    /// <summary>Evento corregido, si <see cref="Objetivo"/> es <see cref="ObjetivoCorreccion.Evento"/>.</summary>
    public Guid? EventoCorregidoId { get; set; }

    public required string Motivo { get; set; }

    /// <summary>JSON con los campos corregidos tal como estaban. Nunca lleva datos personales (ver <see cref="DatosPersonales"/>).</summary>
    public required string VersionAnterior { get; set; }

    /// <summary>JSON con los mismos campos ya corregidos.</summary>
    public required string VersionNueva { get; set; }

    public EventoCorreccion Evento { get; set; } = null!;
    public Evento? EventoCorregido { get; set; }
    public ICollection<CorreccionDatoPersonal> DatosPersonales { get; } = [];
}

/// <summary>
/// El cambio de un dato personal (hoy solo "asignado a") dentro de una corrección. Vive aparte porque es la única parte
/// del historial que la Fase 5 podrá anonimizar (Ley 1581); las versiones de <see cref="Correccion"/> no se tocan nunca.
/// </summary>
public class CorreccionDatoPersonal
{
    public const string CampoAsignadoA = "asignado_a";

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CorreccionId { get; set; }
    public required string Campo { get; set; }
    public string? ValorAnterior { get; set; }
    public string? ValorNuevo { get; set; }

    public Correccion Correccion { get; set; } = null!;
}
