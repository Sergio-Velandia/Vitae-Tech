using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Options;
using SkiaSharp;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Adjuntos;

/// <summary>Para qué se sube un archivo: decide qué tipos se aceptan y cómo se guardan.</summary>
public enum DestinoArchivo
{
    /// <summary>Foto de una evidencia o de la ficha: JPEG, PNG o WebP; se guarda como JPEG.</summary>
    Foto,

    /// <summary>Captura de pantalla: JPEG, PNG o WebP; se guarda como PNG para que el texto quede nítido.</summary>
    Captura,

    /// <summary>Resultado de una herramienta: PDF tal cual, o texto UTF-8 comprimido con Brotli.</summary>
    ResultadoHerramienta,
}

/// <summary>Un archivo ya validado y listo para guardar.</summary>
/// <param name="TipoContenido">Uno de <see cref="Adjunto.TiposPermitidos"/>.</param>
/// <param name="Codificacion">"br" si <paramref name="Contenido"/> va comprimido; si no, null.</param>
/// <param name="Tamano">Bytes del archivo tal como se entrega (antes de comprimir).</param>
/// <param name="Contenido">Lo que se guarda.</param>
public sealed record ArchivoNormalizado(string TipoContenido, string? Codificacion, int Tamano, byte[] Contenido);

/// <summary>Por qué se rechazó un archivo: el código HTTP (400, 413 o 415) y el mensaje para el usuario.</summary>
public sealed record ArchivoRechazado(int Codigo, string Titulo, string Detalle);

/// <summary>
/// Valida un archivo por sus primeros bytes, nunca por la extensión ni por el tipo que dice el navegador, y lo deja en
/// la forma en que se guarda. Las imágenes se vuelven a codificar siempre: así se aplica la orientación, se reducen al
/// lado máximo y se pierden todos los metadatos (el EXIF puede traer el GPS de la oficina o la casa del cliente).
/// </summary>
public sealed class NormalizadorArchivos(IOptions<OpcionesAdjuntos> opciones)
{
    private static readonly UTF8Encoding _utf8Estricto = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private enum Formato { Desconocido, Jpeg, Png, WebP, Pdf, Texto }

    /// <summary>El archivo listo para guardar, o el motivo por el que no se acepta.</summary>
    public (ArchivoNormalizado? Archivo, ArchivoRechazado? Rechazo) Normalizar(byte[] archivo, DestinoArchivo destino)
    {
        if (archivo.Length == 0)
        {
            return Rechazo(StatusCodes.Status400BadRequest, "Archivo vacío", "El archivo no tiene contenido. Elige otro.");
        }

        var formato = Detectar(archivo);
        return destino switch
        {
            DestinoArchivo.Foto or DestinoArchivo.Captura when formato is Formato.Jpeg or Formato.Png or Formato.WebP =>
                Imagen(archivo, destino == DestinoArchivo.Foto),
            DestinoArchivo.Foto or DestinoArchivo.Captura => Rechazo(StatusCodes.Status415UnsupportedMediaType, "Tipo de archivo no admitido",
                "Las fotos y las capturas van en JPEG, PNG o WebP."),
            DestinoArchivo.ResultadoHerramienta when formato == Formato.Pdf =>
                (new ArchivoNormalizado(Adjunto.Pdf, null, archivo.Length, archivo), null),
            DestinoArchivo.ResultadoHerramienta when formato == Formato.Texto =>
                (new ArchivoNormalizado(Adjunto.Texto, Adjunto.Brotli, archivo.Length, Comprimir(archivo)), null),
            _ => Rechazo(StatusCodes.Status415UnsupportedMediaType, "Tipo de archivo no admitido",
                "El resultado de una herramienta va en PDF o en texto (UTF-8). Las imágenes se suben como foto o captura."),
        };
    }

    private static Formato Detectar(ReadOnlySpan<byte> b)
    {
        if (b.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return Formato.Jpeg;
        }

        if (b.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return Formato.Png;
        }

        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8))
        {
            return Formato.WebP;
        }

        if (b.StartsWith("%PDF-"u8))
        {
            return Formato.Pdf;
        }

        return EsTextoPlano(b) ? Formato.Texto : Formato.Desconocido;
    }

    /// <summary>
    /// UTF-8 válido, sin bytes nulos ni caracteres de control raros, y que no empiece como marcado: un HTML o un SVG
    /// disfrazado de texto se rechaza.
    /// </summary>
    private static bool EsTextoPlano(ReadOnlySpan<byte> bytes)
    {
        string texto;
        try
        {
            texto = _utf8Estricto.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return false;
        }

        if (texto.Any(c => char.IsControl(c) && c is not ('\t' or '\n' or '\r' or '\f')))
        {
            return false;
        }

        return !texto.TrimStart('\uFEFF', ' ', '\t', '\r', '\n').StartsWith('<');
    }

    private (ArchivoNormalizado?, ArchivoRechazado?) Imagen(byte[] archivo, bool comoJpeg)
    {
        var o = opciones.Value;
        using var datos = SKData.CreateCopy(archivo);
        using var codec = SKCodec.Create(datos);
        if (codec is null)
        {
            return Rechazo(StatusCodes.Status415UnsupportedMediaType, "Imagen dañada", "No se pudo leer la imagen. Revisa que el archivo abra bien.");
        }

        // Antes de descomprimir: una imagen pequeña en bytes puede ocupar gigas en memoria.
        var info = codec.Info;
        if ((long)info.Width * info.Height > o.MegapixelesMaximos * 1_000_000L)
        {
            return Rechazo(StatusCodes.Status413PayloadTooLarge, "Imagen demasiado grande",
                $"La imagen tiene {info.Width} × {info.Height} píxeles; el máximo es {o.MegapixelesMaximos} megapíxeles. Redúcela y vuelve a subirla.");
        }

        using var original = SKBitmap.Decode(codec);
        if (original is null)
        {
            return Rechazo(StatusCodes.Status415UnsupportedMediaType, "Imagen dañada", "No se pudo leer la imagen. Revisa que el archivo abra bien.");
        }

        // Orientación del EXIF: las 5 a 8 giran 90°, así que el ancho y el alto se intercambian.
        var origen = codec.EncodedOrigin;
        var (ancho, alto) = (int)origen >= 5 ? (original.Height, original.Width) : (original.Width, original.Height);
        var escala = Math.Min(1f, (float)o.LadoMaximoPx / Math.Max(ancho, alto));
        var destino = new SKImageInfo(Math.Max(1, (int)Math.Round(ancho * escala)), Math.Max(1, (int)Math.Round(alto * escala)),
            SKColorType.Rgba8888, SKAlphaType.Premul);

        using var superficie = SKSurface.Create(destino);
        var lienzo = superficie.Canvas;
        // JPEG no tiene transparencia: el fondo queda blanco.
        lienzo.Clear(comoJpeg ? SKColors.White : SKColors.Transparent);
        lienzo.SetMatrix(SKMatrix.CreateScale(
            (float)destino.Width / ancho, (float)destino.Height / alto).PreConcat(Orientacion(origen, original.Width, original.Height)));
        using var imagen = SKImage.FromBitmap(original);
        lienzo.DrawImage(imagen, 0, 0, new SKSamplingOptions(SKCubicResampler.Mitchell));
        lienzo.Flush();

        using var resultado = superficie.Snapshot();
        using var codificada = resultado.Encode(comoJpeg ? SKEncodedImageFormat.Jpeg : SKEncodedImageFormat.Png, o.CalidadJpeg);
        var bytes = codificada.ToArray();
        return (new ArchivoNormalizado(comoJpeg ? Adjunto.Jpeg : Adjunto.Png, null, bytes.Length, bytes), null);
    }

    /// <summary>La transformación que deja la imagen derecha según su orientación EXIF (x' = a·x + b·y + c; y' = d·x + e·y + f).</summary>
    private static SKMatrix Orientacion(SKEncodedOrigin origen, int w, int h) => origen switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
        _ => SKMatrix.Identity,
    };

    private static byte[] Comprimir(byte[] texto)
    {
        using var salida = new MemoryStream();
        using (var brotli = new BrotliStream(salida, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            brotli.Write(texto);
        }

        return salida.ToArray();
    }

    private static (ArchivoNormalizado?, ArchivoRechazado?) Rechazo(int codigo, string titulo, string detalle) =>
        (null, new ArchivoRechazado(codigo, titulo, detalle));
}
