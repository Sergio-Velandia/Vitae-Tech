using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Datos.Configuraciones;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Historial;

/// <summary>
/// Una versión nueva de la parte interna de un evento (RF-12). Trae la parte completa, no solo lo que cambia: la versión
/// anterior se conserva tal cual (RNF-03). Solo admin; el cliente nunca la ve (RNF-02).
/// </summary>
/// <param name="VersionActual" example="1">La versión vigente que estabas viendo; vacío si el evento aún no tiene parte interna. Si alguien guardó otra entre tanto, la respuesta es 409.</param>
/// <param name="Notas" example="El cliente pidió factura a nombre de la empresa.">Notas internas, hasta 4000 caracteres.</param>
/// <param name="Precio" example="180000">Precio en pesos colombianos, entero y sin decimales.</param>
/// <param name="MinutosInvertidos" example="90">Tiempo invertido, en minutos.</param>
/// <param name="MotivoCambio" example="Se cobró también el módulo de RAM.">Por qué cambia; obligatorio desde la segunda versión.</param>
public sealed record NuevaVersionInterna(
    [Range(1, int.MaxValue, ErrorMessage = "La versión actual empieza en 1; déjala vacía si el evento aún no tiene parte interna.")] int? VersionActual,
    [StringLength(LimitesHistorial.Largo, ErrorMessage = "Las notas deben tener como máximo 4000 caracteres."), SinSecretos] string? Notas,
    [Range(0, LimitesParteInterna.PrecioMaximo, ErrorMessage = "El precio va en pesos, sin decimales, entre 0 y 1.000.000.000.")] long? Precio,
    [Range(0, LimitesParteInterna.MinutosMaximos, ErrorMessage = "Los minutos invertidos van de 0 a 100.000.")] int? MinutosInvertidos,
    [StringLength(LimitesHistorial.Medio, ErrorMessage = "El motivo del cambio debe tener como máximo 500 caracteres."), SinSecretos] string? MotivoCambio = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Notas) && Precio is null && MinutosInvertidos is null)
        {
            yield return new ValidationResult("Escribe al menos las notas, el precio o los minutos invertidos.",
                [nameof(Notas), nameof(Precio), nameof(MinutosInvertidos)]);
        }

        if (VersionActual is not null && string.IsNullOrWhiteSpace(MotivoCambio))
        {
            yield return new ValidationResult("Escribe por qué cambia la parte interna: la versión anterior se conserva.",
                [nameof(MotivoCambio)]);
        }
    }
}

/// <summary>Límites de la parte interna.</summary>
public static class LimitesParteInterna
{
    /// <summary>Mil millones de pesos: muy por encima de cualquier servicio de un técnico independiente.</summary>
    public const long PrecioMaximo = 1_000_000_000;

    /// <summary>Unos 69 días de trabajo.</summary>
    public const int MinutosMaximos = 100_000;
}

/// <summary>Una versión de la parte interna de un evento. Solo admin.</summary>
/// <param name="Id">Id de esta versión.</param>
/// <param name="EventoId">Evento al que pertenece.</param>
/// <param name="TipoEvento" example="servicio">Tipo de ese evento.</param>
/// <param name="FechaEvento">Fecha del evento (UTC).</param>
/// <param name="NumeroOrden" example="128">Número de orden, si el evento es un servicio.</param>
/// <param name="Version" example="2">1 para la primera; la vigente es la de número mayor.</param>
/// <param name="Notas">Notas internas.</param>
/// <param name="Precio" example="180000">Precio en pesos colombianos, entero.</param>
/// <param name="MinutosInvertidos" example="90">Tiempo invertido, en minutos.</param>
/// <param name="MotivoCambio">Por qué cambió respecto a la versión anterior.</param>
/// <param name="Fecha">Cuándo se guardó esta versión (UTC).</param>
/// <param name="AutorId">Quién la guardó.</param>
/// <param name="AutorNombre" example="Técnico Vitae">Su nombre.</param>
public sealed record ParteInternaDto(
    Guid Id, Guid EventoId, TipoEvento TipoEvento, DateTimeOffset FechaEvento, long? NumeroOrden, int Version, string? Notas,
    long? Precio, int? MinutosInvertidos, string? MotivoCambio, DateTimeOffset Fecha, Guid AutorId, string AutorNombre);
