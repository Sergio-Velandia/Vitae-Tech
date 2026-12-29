namespace VitaeTech.Api.Dominio;

/// <summary>
/// Una solicitud para borrar los datos de una persona (Ley 1581, RF-21), tenga cuenta o no. Solo la ve el técnico. Mientras está abierta,
/// es lo único que permite tachar un registro del historial: lo exigen los triggers de la migración Supresiones.
/// </summary>
public class Supresion
{
    /// <summary>Lo que se lee donde había un dato borrado. La misma constante está en la función <c>vitae_marca_borrado</c>.</summary>
    public const string Marca = "[dato personal borrado]";

    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>La cuenta que se borró o se va a borrar, si la persona tiene una.</summary>
    public Guid? UsuarioId { get; set; }

    /// <summary>Día en que llegó la solicitud.</summary>
    public required DateOnly SolicitadaEn { get; init; }

    /// <summary>Último día para atenderla: 15 días hábiles, sin descontar festivos, así que nunca es posterior a la legal.</summary>
    public required DateOnly Limite { get; init; }

    /// <summary>
    /// Cómo llegó. Es una lista y no un texto: en un texto se puede escribir el nombre de la persona, y la constancia lo guardaría para
    /// siempre. Compararlo con el dato no basta, porque un nombre mal escrito no coincide.
    /// </summary>
    public required MedioSolicitud Medio { get; init; }

    public required Guid RegistradaPor { get; init; }
    public required DateTimeOffset RegistradaEn { get; init; }

    /// <summary>Si tiene valor, está cerrada y ya no permite borrar nada.</summary>
    public DateTimeOffset? AtendidaEn { get; set; }

    public Guid? AtendidaPor { get; set; }

    public ICollection<RegistroSupresion> Registros { get; } = [];
}

/// <summary>Por dónde llegó una solicitud de borrado.</summary>
public enum MedioSolicitud
{
    Correo,
    Telefono,
    EnPersona,
    OtroMedio,
}

/// <summary>
/// Constancia de cada cosa borrada: quién, cuándo y dónde. Nunca dice qué. La escribe el mismo trigger que permite el cambio, así que no
/// se puede tachar sin que quede.
/// </summary>
public class RegistroSupresion
{
    public Guid Id { get; private init; }
    public Guid SupresionId { get; private init; }
    public DateTimeOffset Fecha { get; private init; }
    public Guid AutorId { get; private init; }
    public string Tabla { get; private init; } = null!;
    public Guid RegistroId { get; private init; }
    public string Campo { get; private init; } = null!;
}
