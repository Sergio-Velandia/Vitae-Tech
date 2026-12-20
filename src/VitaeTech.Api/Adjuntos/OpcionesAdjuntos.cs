using System.ComponentModel.DataAnnotations;

namespace VitaeTech.Api.Adjuntos;

/// <summary>Límites de los adjuntos (sección "Adjuntos"; en variables de entorno, Adjuntos__*). Ver docs/decisiones.md.</summary>
public sealed class OpcionesAdjuntos
{
    public const string Seccion = "Adjuntos";

    /// <summary>Tope de una petición de subida. Ningún límite configurable puede pasarlo.</summary>
    public const int TopePeticionBytes = 30 * 1024 * 1024;

    /// <summary>Tamaño máximo de un archivo subido. Si pasa, 413.</summary>
    [Range(1, TopePeticionBytes - (1024 * 1024))]
    public int TamanoMaximoBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>Evidencias por servicio.</summary>
    [Range(1, 1000)]
    public int EvidenciasPorServicio { get; set; } = 20;

    /// <summary>Lado más largo de una imagen guardada; las más grandes se reducen.</summary>
    [Range(256, 8192)]
    public int LadoMaximoPx { get; set; } = 2048;

    /// <summary>Megapíxeles de una imagen subida, para frenar archivos que se inflan al descomprimirse. Si pasa, 413.</summary>
    [Range(1, 200)]
    public int MegapixelesMaximos { get; set; } = 40;

    /// <summary>Calidad de las fotos al volver a codificarlas como JPEG.</summary>
    [Range(50, 95)]
    public int CalidadJpeg { get; set; } = 80;
}
