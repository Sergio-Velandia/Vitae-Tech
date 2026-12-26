using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Datos.Configuraciones;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Historial;

/// <summary>
/// Una corrección (RF-13): de una etapa de un servicio, de un cambio de componente o de los datos del equipo y su ficha.
/// Se envía exactamente una de las tres partes, con el contenido completo como debe quedar. Lo corregido no se edita:
/// la corrección guarda la versión anterior y la nueva de los campos que cambian.
/// </summary>
/// <param name="Motivo" example="El diagnóstico decía 4 GB y el equipo tenía 8 GB.">Por qué se corrige, de 5 a 500 caracteres. El cliente lo ve.</param>
/// <param name="Etapa">Corrige el texto de una etapa de un servicio.</param>
/// <param name="Cambio">Corrige un cambio de componente o de software.</param>
/// <param name="Equipo">Corrige la identificación o la ficha del equipo.</param>
/// <param name="VersionEquipo" example="1042">La <c>version</c> del equipo que se estaba viendo. Si ya no es la vigente, 409.</param>
public sealed record NuevaCorreccion(
    [Required(ErrorMessage = "Escribe por qué se corrige."), StringLength(LimitesHistorial.Medio, MinimumLength = 5, ErrorMessage = "El motivo debe tener entre 5 y 500 caracteres."), SinSecretos] string Motivo,
    CorreccionEtapa? Etapa = null,
    CorreccionCambio? Cambio = null,
    CorreccionEquipo? Equipo = null,
    [Required(ErrorMessage = VersionDesactualizada.Falta)] uint? VersionEquipo = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var partes = new object?[] { Etapa, Cambio, Equipo }.Count(p => p is not null);
        if (partes != 1)
        {
            yield return new ValidationResult("Corrige una sola cosa por vez: envía la etapa, el cambio o el equipo.",
                [nameof(Etapa), nameof(Cambio), nameof(Equipo)]);
        }
    }
}

/// <summary>
/// El texto completo de una etapa, como debe quedar. Cada etapa tiene sus campos: Ingreso, lo que busca el cliente;
/// Diagnóstico, el diagnóstico y la solución propuesta; Tratamiento, lo que se hizo y por qué; todas, la observación
/// y la fecha. Los cambios de componente no se corrigen aquí.
/// </summary>
/// <param name="ServicioId">Servicio.</param>
/// <param name="Etapa" example="diagnostico">"ingreso", "diagnostico", "tratamiento" o "entrega".</param>
/// <param name="LoQueBuscaCliente">Solo en Ingreso, obligatorio.</param>
/// <param name="Diagnostico">Solo en Diagnóstico, obligatorio.</param>
/// <param name="SolucionPropuesta">Solo en Diagnóstico, obligatoria.</param>
/// <param name="LoQueSeHizo">Solo en Tratamiento, obligatorio.</param>
/// <param name="Motivo">Por qué se hizo; solo en Tratamiento, obligatorio.</param>
/// <param name="Observacion">Opcional en cualquier etapa; vacía, borra la que había.</param>
/// <param name="Fecha">La fecha correcta de la etapa (UTC). Vacía, se conserva la vigente. No puede ser futura ni quedar antes de la etapa anterior o después de la siguiente.</param>
public sealed record CorreccionEtapa(
    [Required(ErrorMessage = "Indica el servicio.")] Guid? ServicioId,
    [Required(ErrorMessage = "Indica la etapa.")] Etapa? Etapa,
    [StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "Lo que busca el cliente debe tener entre 5 y 4000 caracteres."), SinSecretos] string? LoQueBuscaCliente = null,
    [StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "El diagnóstico debe tener entre 5 y 4000 caracteres."), SinSecretos] string? Diagnostico = null,
    [StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "La solución propuesta debe tener entre 5 y 4000 caracteres."), SinSecretos] string? SolucionPropuesta = null,
    [StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "Lo que se hizo debe tener entre 5 y 4000 caracteres."), SinSecretos] string? LoQueSeHizo = null,
    [StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "El porqué debe tener entre 5 y 4000 caracteres."), SinSecretos] string? Motivo = null,
    [StringLength(LimitesHistorial.Largo), SinSecretos] string? Observacion = null,
    DateTimeOffset? Fecha = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var error in ValidacionFechas.NoFutura(Fecha, nameof(Fecha)))
        {
            yield return error;
        }

        if (Etapa is not { } etapa)
        {
            yield break;
        }

        var campos = new (string Nombre, string? Valor, Etapa Duena)[]
        {
            (nameof(LoQueBuscaCliente), LoQueBuscaCliente, Dominio.Etapa.Ingreso),
            (nameof(Diagnostico), Diagnostico, Dominio.Etapa.Diagnostico),
            (nameof(SolucionPropuesta), SolucionPropuesta, Dominio.Etapa.Diagnostico),
            (nameof(LoQueSeHizo), LoQueSeHizo, Dominio.Etapa.Tratamiento),
            (nameof(Motivo), Motivo, Dominio.Etapa.Tratamiento),
        };
        foreach (var (nombre, valor, duena) in campos)
        {
            if (duena == etapa && string.IsNullOrWhiteSpace(valor))
            {
                yield return new ValidationResult("Este campo es obligatorio en la etapa que corriges: envíalo como debe quedar.", [nombre]);
            }
            else if (duena != etapa && valor is not null)
            {
                yield return new ValidationResult("Este campo no es de la etapa que corriges. Déjalo vacío.", [nombre]);
            }
        }
    }
}

/// <summary>Un cambio de componente o de software, como debe quedar. La clase, el campo de la ficha y los equipos relacionados no se corrigen.</summary>
/// <param name="CambioId">Id del evento del cambio.</param>
/// <param name="Componente" example="Memoria RAM">Qué cambió.</param>
/// <param name="Antes" example="8 GB DDR4">Lo que había.</param>
/// <param name="Despues" example="16 GB DDR4">Lo que quedó.</param>
public sealed record CorreccionCambio(
    [Required(ErrorMessage = "Indica el cambio.")] Guid? CambioId,
    [Required(ErrorMessage = "Escribe qué componente cambió."), StringLength(LimitesHistorial.Corto, MinimumLength = 2), SinSecretos] string Componente,
    [StringLength(LimitesHistorial.Medio), SinSecretos] string? Antes = null,
    [StringLength(LimitesHistorial.Medio), SinSecretos] string? Despues = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Antes) && string.IsNullOrWhiteSpace(Despues))
        {
            yield return new ValidationResult("Escribe lo que había, lo que quedó o los dos.", [nameof(Antes), nameof(Despues)]);
        }
    }
}

/// <summary>
/// Los datos del equipo, completos y como deben quedar: la identificación, la ficha o las dos. El cambio de "asignado
/// a" no entra en las versiones de la corrección: queda aparte, porque es un dato personal (Ley 1581).
/// </summary>
/// <param name="Identificacion">Tipo, marca, modelo, serial y código interno.</param>
/// <param name="Ficha">La ficha técnica completa.</param>
public sealed record CorreccionEquipo(DatosIdentificacion? Identificacion, DatosFicha? Ficha) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Identificacion is null && Ficha is null)
        {
            yield return new ValidationResult("Envía la identificación, la ficha o las dos.", [nameof(Identificacion), nameof(Ficha)]);
        }
    }
}
