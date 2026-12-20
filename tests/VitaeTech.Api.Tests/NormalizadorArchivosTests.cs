using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Options;
using SkiaSharp;
using VitaeTech.Api.Adjuntos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// El normalizador por sí solo, sin base de datos: así también se puede correr en un contenedor Linux para comprobar los
/// binarios nativos de SkiaSharp.
/// </summary>
public class NormalizadorArchivosTests
{
    private readonly NormalizadorArchivos _normalizador = new(Options.Create(new OpcionesAdjuntos()));

    [Fact]
    public void La_foto_pierde_el_exif_y_queda_derecha_segun_su_orientacion()
    {
        // Orientación 6: el celular guardó la foto acostada y pide girarla 90° a la derecha para verla.
        var original = Imagenes.JpegConExif(80, 40, orientacion: 6);
        Assert.Contains(Imagenes.CentinelaExif, Encoding.ASCII.GetString(original));

        var archivo = Aceptado(original, DestinoArchivo.Foto);

        Assert.Equal(Adjunto.Jpeg, archivo.TipoContenido);
        Assert.DoesNotContain(Imagenes.CentinelaExif, Encoding.ASCII.GetString(archivo.Contenido));
        Assert.DoesNotContain("Exif", Encoding.ASCII.GetString(archivo.Contenido));
        using var codec = SKCodec.Create(new MemoryStream(archivo.Contenido));
        Assert.Equal(SKEncodedOrigin.TopLeft, codec.EncodedOrigin);
        using var imagen = SKBitmap.Decode(archivo.Contenido);
        Assert.Equal((40, 80), (imagen.Width, imagen.Height));
        // La mitad izquierda (roja) queda arriba al girar a la derecha.
        AssertColor(SKColors.Red, imagen.GetPixel(20, 10));
        AssertColor(SKColors.Blue, imagen.GetPixel(20, 70));
    }

    [Fact]
    public void Una_imagen_grande_se_reduce_al_lado_maximo()
    {
        var archivo = Aceptado(Imagenes.DosColores(3000, 1000), DestinoArchivo.Foto);

        using var imagen = SKBitmap.Decode(archivo.Contenido);
        Assert.Equal((2048, 683), (imagen.Width, imagen.Height));
    }

    [Fact]
    public void Una_captura_se_guarda_como_png_sin_reducir_si_cabe()
    {
        var archivo = Aceptado(Imagenes.DosColores(300, 200, SKEncodedImageFormat.Jpeg), DestinoArchivo.Captura);

        Assert.Equal(Adjunto.Png, archivo.TipoContenido);
        using var imagen = SKBitmap.Decode(archivo.Contenido);
        Assert.Equal((300, 200), (imagen.Width, imagen.Height));
    }

    [Fact]
    public void Una_foto_en_webp_se_acepta_y_queda_en_jpeg()
    {
        var archivo = Aceptado(Imagenes.DosColores(64, 64, SKEncodedImageFormat.Webp), DestinoArchivo.Foto);

        Assert.Equal(Adjunto.Jpeg, archivo.TipoContenido);
    }

    [Fact]
    public void Una_imagen_de_demasiados_megapixeles_se_rechaza_antes_de_descomprimirla()
    {
        // 10000 × 5000 = 50 megapíxeles en menos de 100 bytes.
        var rechazo = Rechazado(Imagenes.PngSoloCabecera(10_000, 5_000), DestinoArchivo.Foto);

        Assert.Equal(413, rechazo.Codigo);
        Assert.Contains("megapíxeles", rechazo.Detalle);
    }

    [Theory]
    [InlineData("<!DOCTYPE html><html><body>hola</body></html>", DestinoArchivo.Foto)]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"/>", DestinoArchivo.Captura)]
    [InlineData("  \n<svg xmlns=\"http://www.w3.org/2000/svg\"/>", DestinoArchivo.ResultadoHerramienta)]
    [InlineData("<html><script>alert(1)</script></html>", DestinoArchivo.ResultadoHerramienta)]
    public void El_marcado_se_rechaza_aunque_diga_ser_otra_cosa(string contenido, DestinoArchivo destino) =>
        Assert.Equal(415, Rechazado(Encoding.UTF8.GetBytes(contenido), destino).Codigo);

    [Fact]
    public void Los_binarios_que_no_son_imagen_pdf_ni_texto_se_rechazan()
    {
        byte[] zip = [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00];
        byte[] exe = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00];
        byte[] latin1 = Encoding.Latin1.GetBytes("Diagnóstico");

        Assert.Equal(415, Rechazado(zip, DestinoArchivo.ResultadoHerramienta).Codigo);
        Assert.Equal(415, Rechazado(exe, DestinoArchivo.ResultadoHerramienta).Codigo);
        Assert.Equal(415, Rechazado(latin1, DestinoArchivo.ResultadoHerramienta).Codigo);
        Assert.Equal(415, Rechazado(Encoding.UTF8.GetBytes("%PDF-1.7 falso"), DestinoArchivo.Foto).Codigo);
    }

    [Fact]
    public void Una_imagen_cortada_se_rechaza()
    {
        var jpeg = Imagenes.DosColores(64, 64, SKEncodedImageFormat.Jpeg);

        Assert.Equal(415, Rechazado(jpeg[..20], DestinoArchivo.Foto).Codigo);
    }

    [Fact]
    public void El_pdf_queda_igual_y_el_texto_se_comprime_sin_perder_un_byte()
    {
        var pdf = Encoding.ASCII.GetBytes("%PDF-1.4\n% prueba\n%%EOF\n");
        var texto = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("Prueba de disco: sin sectores dañados. ñ\n", 200)));

        var comoPdf = Aceptado(pdf, DestinoArchivo.ResultadoHerramienta);
        var comoTexto = Aceptado(texto, DestinoArchivo.ResultadoHerramienta);

        Assert.Equal((Adjunto.Pdf, (string?)null), (comoPdf.TipoContenido, comoPdf.Codificacion));
        Assert.Equal(pdf, comoPdf.Contenido);
        Assert.Equal((Adjunto.Texto, Adjunto.Brotli, texto.Length), (comoTexto.TipoContenido, comoTexto.Codificacion, comoTexto.Tamano));
        Assert.True(comoTexto.Contenido.Length < texto.Length / 10);
        using var salida = new MemoryStream();
        new BrotliStream(new MemoryStream(comoTexto.Contenido), CompressionMode.Decompress).CopyTo(salida);
        Assert.Equal(texto, salida.ToArray());
    }

    [Fact]
    public void Un_archivo_vacio_es_un_400() =>
        Assert.Equal(400, Rechazado([], DestinoArchivo.ResultadoHerramienta).Codigo);

    private ArchivoNormalizado Aceptado(byte[] archivo, DestinoArchivo destino)
    {
        var (resultado, rechazo) = _normalizador.Normalizar(archivo, destino);
        Assert.True(rechazo is null, rechazo?.Detalle);
        return resultado!;
    }

    private ArchivoRechazado Rechazado(byte[] archivo, DestinoArchivo destino)
    {
        var (resultado, rechazo) = _normalizador.Normalizar(archivo, destino);
        Assert.Null(resultado);
        return rechazo!;
    }

    /// <summary>Compara con tolerancia: el JPEG no guarda los colores exactos.</summary>
    private static void AssertColor(SKColor esperado, SKColor real) =>
        Assert.True(Math.Abs(esperado.Red - real.Red) < 40 && Math.Abs(esperado.Green - real.Green) < 40 && Math.Abs(esperado.Blue - real.Blue) < 40,
            $"Se esperaba {esperado} y llegó {real}.");
}
