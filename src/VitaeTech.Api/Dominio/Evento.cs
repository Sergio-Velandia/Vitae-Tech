namespace VitaeTech.Api.Dominio;

/// <summary>
/// Algo que le pasó a un equipo, con autor, rol y fecha. Es la línea de vida del ER. Ningún evento se edita ni se borra
/// (RNF-03): la base de datos lo impide con un trigger.
/// </summary>
public abstract class Evento
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid EquipoId { get; set; }

    /// <summary>
    /// La empresa que tenía el equipo cuando pasó esto. No cambia si el equipo se traslada: de ella depende quién lo ve. Una
    /// corrección lleva la del registro que corrige. Lo comprueba un trigger.
    /// </summary>
    public required Guid EmpresaId { get; init; }

    public TipoEvento Tipo { get; protected set; }
    public DateTimeOffset Fecha { get; set; }
    public Guid AutorId { get; set; }
    public Rol RolAutor { get; set; }

    public Equipo Equipo { get; set; } = null!;
}

/// <summary>El equipo entra al inventario. Si lo registra un cliente, queda pendiente de revisión.</summary>
public sealed class EventoAlta : Evento
{
    public EventoAlta() => Tipo = TipoEvento.Alta;

    /// <summary>Lo que contó el cliente al registrarlo. Se propone como "lo que busca el cliente" al confirmar.</summary>
    public string? QueLePasa { get; set; }
}

/// <summary>El admin verificó los datos y el equipo pasa a activo. Ampliación del ER (ver docs/decisiones.md).</summary>
public sealed class EventoConfirmacion : Evento
{
    public EventoConfirmacion() => Tipo = TipoEvento.Confirmacion;

    /// <summary>JSON con los datos anteriores, solo si el admin los corrigió al confirmar.</summary>
    public string? VersionAnterior { get; set; }
}

/// <summary>El admin rechazó un equipo pendiente. Ampliación del ER (ver docs/decisiones.md).</summary>
public sealed class EventoRechazo : Evento
{
    public EventoRechazo() => Tipo = TipoEvento.Rechazo;

    public required string Motivo { get; set; }
}

/// <summary>El equipo sale del inventario. No se borra: conserva su historial.</summary>
public sealed class EventoBaja : Evento
{
    public EventoBaja() => Tipo = TipoEvento.Baja;

    public required string Motivo { get; set; }
}

/// <summary>Un servicio técnico al equipo (RF-10). Su detalle y sus etapas viven en <see cref="Dominio.Servicio"/>.</summary>
public sealed class EventoServicio : Evento
{
    public EventoServicio() => Tipo = TipoEvento.Servicio;

    public Servicio Servicio { get; set; } = null!;
}

/// <summary>Un componente o un software que cambió dentro de un servicio. Detalle en <see cref="Dominio.CambioComponente"/>.</summary>
public sealed class EventoCambioComponente : Evento
{
    public EventoCambioComponente() => Tipo = TipoEvento.CambioComponente;

    public CambioComponente Cambio { get; set; } = null!;
}

/// <summary>Corrige un registro sin reescribirlo (RF-13). Detalle en <see cref="Dominio.Correccion"/>.</summary>
public sealed class EventoCorreccion : Evento
{
    public EventoCorreccion() => Tipo = TipoEvento.Correccion;

    public Correccion Correccion { get; set; } = null!;
}

/// <summary>El equipo llegó a esta empresa desde otra (RF-20). Detalle en <see cref="Dominio.Traslado"/>.</summary>
public sealed class EventoTraslado : Evento
{
    public EventoTraslado() => Tipo = TipoEvento.Traslado;

    public Traslado Traslado { get; set; } = null!;
}
