namespace VitaeTech.Api.Dominio;

/// <summary>
/// Detalle de un <see cref="EventoServicio"/> (RF-10). Lo que se sabe en cada etapa va en una fila nueva de
/// <see cref="EtapaServicio"/>: la fila del evento no se edita (RNF-03).
/// </summary>
public class Servicio
{
    public Guid EventoId { get; set; }

    /// <summary>Número de la orden de servicio: lo asigna una secuencia de PostgreSQL. Puede tener huecos.</summary>
    public long NumeroOrden { get; set; }

    /// <summary>Lo que pide el cliente al entregar el equipo (etapa Ingreso).</summary>
    public required string LoQueBuscaCliente { get; set; }

    public EventoServicio Evento { get; set; } = null!;
    public ICollection<EtapaServicio> Etapas { get; } = [];
    public ICollection<CambioComponente> Cambios { get; } = [];
    public ICollection<Evidencia> Evidencias { get; } = [];
}

/// <summary>
/// En qué va un servicio, en una fila: su etapa y sus fechas vigentes (con sus correcciones). Es una vista de la base:
/// sirve para listar y filtrar equipos por su último servicio sin recorrer eventos y etapas. Nunca se guarda.
/// </summary>
public class ResumenServicio
{
    public Guid ServicioId { get; init; }
    public Guid EquipoId { get; init; }

    /// <summary>La empresa que tenía el equipo cuando se abrió el servicio.</summary>
    public Guid EmpresaId { get; init; }

    public long NumeroOrden { get; init; }

    /// <summary>La última etapa registrada.</summary>
    public Etapa Etapa { get; init; }

    public DateTimeOffset Ingreso { get; init; }

    /// <summary>Vacía mientras el servicio sigue abierto.</summary>
    public DateTimeOffset? Entrega { get; init; }

    public Equipo Equipo { get; init; } = null!;
}

/// <summary>
/// Una etapa alcanzada por un servicio, con su fecha, su autor y lo que se supo en ella. Una fila por etapa, solo hacia
/// adelante: Ingreso, Diagnóstico (diagnóstico y solución propuesta), Tratamiento (lo que se hizo y por qué) y Entrega.
/// </summary>
public class EtapaServicio
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ServicioId { get; set; }
    public Etapa Etapa { get; set; }
    public DateTimeOffset Fecha { get; set; }
    public Guid AutorId { get; set; }

    // Diagnóstico.
    public string? Diagnostico { get; set; }
    public string? SolucionPropuesta { get; set; }

    // Tratamiento.
    public string? LoQueSeHizo { get; set; }

    /// <summary>Por qué se hizo lo que se hizo.</summary>
    public string? Motivo { get; set; }

    /// <summary>Observación libre de cualquier etapa (por ejemplo, el estado en que se entrega).</summary>
    public string? Observacion { get; set; }

    public Servicio Servicio { get; set; } = null!;
}

/// <summary>Detalle de un <see cref="EventoCambioComponente"/>: qué cambió, de qué a qué, y en qué servicio.</summary>
public class CambioComponente
{
    public Guid EventoId { get; set; }
    public Guid ServicioId { get; set; }
    public ClaseCambio Clase { get; set; }
    public required string Componente { get; set; }

    /// <summary>Lo que había. Vacío si se instaló algo nuevo.</summary>
    public string? Antes { get; set; }

    /// <summary>Lo que quedó. Vacío si se retiró sin reemplazo.</summary>
    public string? Despues { get; set; }

    /// <summary>Campo de la ficha que se actualizó con este cambio, si alguno.</summary>
    public CampoFicha? CampoFicha { get; set; }

    /// <summary>Equipo del que salió la pieza instalada, si vino de otro equipo inventariado.</summary>
    public Guid? EquipoOrigenId { get; set; }

    /// <summary>Equipo al que fue a parar la pieza retirada, si fue a otro equipo inventariado.</summary>
    public Guid? EquipoDestinoId { get; set; }

    public EventoCambioComponente Evento { get; set; } = null!;
    public Servicio Servicio { get; set; } = null!;
}
