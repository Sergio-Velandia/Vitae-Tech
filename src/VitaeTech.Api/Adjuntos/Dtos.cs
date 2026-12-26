using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using VitaeTech.Api.Datos.Configuraciones;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Adjuntos;

/// <summary>Una evidencia nueva, en multipart/form-data.</summary>
public sealed class NuevaEvidencia
{
    /// <summary>"resultado_herramienta" (PDF o texto), "foto" o "captura" (JPEG, PNG o WebP).</summary>
    /// <example>foto</example>
    [FromForm(Name = "tipo"), Required(ErrorMessage = "Indica el tipo de evidencia.")]
    [AllowedValues("resultado_herramienta", "foto", "captura", ErrorMessage = "El tipo es \"resultado_herramienta\", \"foto\" o \"captura\".")]
    public string? Tipo { get; init; }

    /// <summary>Qué muestra, hasta 500 caracteres. El cliente la ve.</summary>
    /// <example>Temperatura del procesador antes de limpiar el ventilador.</example>
    [FromForm(Name = "descripcion")]
    [StringLength(LimitesHistorial.Medio, ErrorMessage = "La descripción debe tener como máximo 500 caracteres."), SinSecretos]
    public string? Descripcion { get; init; }

    /// <summary>El archivo, de hasta 10 MB.</summary>
    [FromForm(Name = "archivo"), Required(ErrorMessage = "Adjunta el archivo.")]
    public IFormFile? Archivo { get; init; }
}

/// <summary>La foto del equipo para su ficha, en multipart/form-data.</summary>
public sealed class NuevaFoto
{
    /// <summary>JPEG, PNG o WebP, de hasta 10 MB. Se guarda como JPEG de máximo 2048 px y sin metadatos.</summary>
    [FromForm(Name = "archivo"), Required(ErrorMessage = "Adjunta la foto.")]
    public IFormFile? Archivo { get; init; }

    /// <summary>Por qué se cambia la foto; si se omite, queda "Se agregó la foto del equipo" o "Se cambió la foto del equipo".</summary>
    /// <example>La foto anterior no mostraba la etiqueta de activo.</example>
    [FromForm(Name = "motivo")]
    [StringLength(LimitesHistorial.Medio, MinimumLength = 5, ErrorMessage = "El motivo debe tener entre 5 y 500 caracteres."), SinSecretos]
    public string? Motivo { get; init; }

    /// <summary>La <c>version</c> del equipo que se estaba viendo. Si ya no es la vigente, 409.</summary>
    /// <example>1042</example>
    [FromForm(Name = "versionEquipo"), Required(ErrorMessage = VersionDesactualizada.Falta)]
    public uint? VersionEquipo { get; init; }
}
