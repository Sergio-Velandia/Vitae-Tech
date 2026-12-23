using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace VitaeTech.Api.Validacion;

/// <summary>
/// Mensajes de validación en español para los atributos que no traen uno propio (<c>[Required]</c>,
/// <c>[StringLength]</c>, <c>[Range]</c>…). Sin esto, la API responde los mensajes por defecto de .NET, en inglés.
/// El frontend muestra cada mensaje junto a su campo, así que no repiten el nombre del dato.
/// </summary>
internal sealed class MensajesEnEspanol : IValidationMetadataProvider
{
    public const string Obligatorio = "Este dato es obligatorio.";

    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        foreach (var atributo in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
        {
            if (SinMensajePropio(atributo) && Mensaje(atributo) is { } mensaje)
            {
                atributo.ErrorMessage = mensaje;
            }
        }
    }

    /// <summary>
    /// <c>[EmailAddress]</c> trae su mensaje en inglés como si fuera propio (ErrorMessage no queda vacío): se reconoce
    /// comparándolo con el de un atributo recién creado.
    /// </summary>
    private static readonly string? MensajeCorreoPorDefecto = new EmailAddressAttribute().ErrorMessage;

    private static bool SinMensajePropio(ValidationAttribute atributo) =>
        atributo.ErrorMessageResourceName is null
        && (atributo.ErrorMessage is null || (atributo is EmailAddressAttribute && atributo.ErrorMessage == MensajeCorreoPorDefecto));

    /// <summary>
    /// Plantilla para cada atributo. Los marcadores son los de .NET: en <c>StringLength</c>, {1} es el máximo y {2}
    /// el mínimo; en <c>Range</c>, {1} el mínimo y {2} el máximo; en <c>MaxLength</c> y <c>MinLength</c>, {1} el límite.
    /// </summary>
    internal static string? Mensaje(ValidationAttribute atributo) => atributo switch
    {
        RequiredAttribute => Obligatorio,
        StringLengthAttribute { MinimumLength: > 0 } => "Debe tener entre {2} y {1} caracteres.",
        StringLengthAttribute => "Debe tener como máximo {1} caracteres.",
        RangeAttribute => "Debe estar entre {1} y {2}.",
        MaxLengthAttribute => "Debe tener como máximo {1} caracteres.",
        MinLengthAttribute => "Debe tener al menos {1} caracteres.",
        EmailAddressAttribute => "Escribe un correo completo, como nombre@empresa.com.",
        _ => null,
    };

    /// <summary>Los mensajes del enlace de modelos (valores que no se pudieron leer) y el título de los 400.</summary>
    public static void Configurar(MvcOptions opciones)
    {
        opciones.ModelMetadataDetailsProviders.Add(new MensajesEnEspanol());
        var mensajes = opciones.ModelBindingMessageProvider;
        mensajes.SetValueMustNotBeNullAccessor(_ => Obligatorio);
        mensajes.SetMissingBindRequiredValueAccessor(_ => Obligatorio);
        mensajes.SetMissingKeyOrValueAccessor(() => Obligatorio);
        mensajes.SetMissingRequestBodyRequiredValueAccessor(() => "Falta el cuerpo de la petición.");
        mensajes.SetAttemptedValueIsInvalidAccessor((valor, _) => $"El valor \"{valor}\" no es válido.");
        mensajes.SetNonPropertyAttemptedValueIsInvalidAccessor(valor => $"El valor \"{valor}\" no es válido.");
        mensajes.SetUnknownValueIsInvalidAccessor(_ => "El valor no es válido.");
        mensajes.SetNonPropertyUnknownValueIsInvalidAccessor(() => "El valor no es válido.");
        mensajes.SetValueIsInvalidAccessor(valor => $"El valor \"{valor}\" no es válido.");
        mensajes.SetValueMustBeANumberAccessor(_ => "Debe ser un número.");
        mensajes.SetNonPropertyValueMustBeANumberAccessor(() => "Debe ser un número.");
    }

    /// <summary>Título de las respuestas 400 de validación, que .NET escribe en inglés.</summary>
    public const string TituloValidacion = "Los datos no son válidos.";

    public static void TraducirTitulo(Microsoft.AspNetCore.Http.ProblemDetailsContext contexto)
    {
        if (contexto.ProblemDetails is HttpValidationProblemDetails { Title: "One or more validation errors occurred." } problema)
        {
            problema.Title = TituloValidacion;
        }
    }
}
