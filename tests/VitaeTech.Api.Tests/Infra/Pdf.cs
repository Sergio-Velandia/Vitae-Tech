using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>
/// Lee los PDF de la API con PdfPig. En un PDF el texto va codificado por glifos de una fuente subconjuntada: buscar
/// un centinela en los bytes no sirve, hay que extraer el texto como lo haría un lector.
/// </summary>
public static class Pdf
{
    /// <summary>El texto de cada página, con las palabras separadas por un espacio (los saltos de línea también).</summary>
    public static IReadOnlyList<string> Paginas(byte[] pdf)
    {
        using var documento = PdfDocument.Open(pdf);
        return [.. documento.GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text)))];
    }

    /// <summary>Todo el texto, página tras página.</summary>
    public static string Texto(byte[] pdf) => string.Join("\n", Paginas(pdf));

    /// <summary>
    /// Lee el QR de la primera página: pinta las formas rellenas de la mitad derecha de la hoja, que son solo las del código, y las lee.
    /// Devuelve lo que dice y la caja que ocupa, en puntos y con el origen abajo a la izquierda.
    /// </summary>
    public static (string Texto, PdfRectangle Caja) Qr(byte[] pdf)
    {
        using var documento = PdfDocument.Open(pdf);
        var pagina = documento.GetPage(1);
        // El QR está en la mitad derecha; a la izquierda, la placa de la marca también es una forma rellena.
        var cajas = pagina.Paths.Where(p => p.IsFilled).SelectMany(p => p).Select(s => s.GetBoundingRectangle()).OfType<PdfRectangle>()
            .Where(c => c.Left > pagina.Width / 2).ToList();
        const int Escala = 4;
        int ancho = (int)pagina.Width * Escala, alto = (int)pagina.Height * Escala;
        var pixeles = Enumerable.Repeat((byte)255, ancho * alto).ToArray();
        foreach (var caja in cajas)
        {
            var izquierda = (int)Math.Round(caja.Left * Escala);
            var largo = (int)Math.Round(caja.Right * Escala) - izquierda;
            for (var y = (int)Math.Round((pagina.Height - caja.Top) * Escala); y < (int)Math.Round((pagina.Height - caja.Bottom) * Escala); y++)
            {
                Array.Fill(pixeles, (byte)0, (y * ancho) + izquierda, largo);
            }
        }

        var fuente = new RGBLuminanceSource(pixeles, ancho, alto, RGBLuminanceSource.BitmapFormat.Gray8);
        var resultado = new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(fuente)), EtiquetaTests.LecturaExacta);
        Assert.NotNull(resultado);
        return (resultado.Text, new PdfRectangle(cajas.Min(c => c.Left), cajas.Min(c => c.Bottom), cajas.Max(c => c.Right), cajas.Max(c => c.Top)));
    }

    /// <summary>Las palabras de la primera página con el lugar que ocupan.</summary>
    public static IReadOnlyList<(string Texto, PdfRectangle Caja)> PalabrasDeLaPrimera(byte[] pdf)
    {
        using var documento = PdfDocument.Open(pdf);
        return [.. documento.GetPage(1).GetWords().Select(w => (w.Text, w.BoundingBox))];
    }

    /// <summary>Las palabras de todas las páginas que quedan entre los márgenes; lo que se sale de la hoja no se ve.</summary>
    public static IReadOnlyList<string> PalabrasDentroDeLaHoja(byte[] pdf)
    {
        using var documento = PdfDocument.Open(pdf);
        return [.. documento.GetPages().SelectMany(p => p.GetWords()).Where(w => w.BoundingBox.Bottom > 50 && w.BoundingBox.Top < 742).Select(w => w.Text)];
    }

    /// <summary>Las páginas donde la última regla de lado a lado, sin contar la del pie, no tiene texto debajo.</summary>
    public static IReadOnlyList<int> ReglasSolasAlPie(byte[] pdf)
    {
        using var documento = PdfDocument.Open(pdf);
        var paginas = new List<int>();
        foreach (var pagina in documento.GetPages())
        {
            var reglas = pagina.Paths.Where(p => p.IsStroked).SelectMany(p => p).Select(s => s.GetBoundingRectangle()).OfType<PdfRectangle>()
                .Where(r => r.Height < 0.1 && r.Width > 400).Select(r => r.Bottom).Order().ToList();
            // La primera desde abajo es la del pie; la siguiente es la última del contenido.
            if (reglas.Count > 1 && !pagina.GetWords().Any(w => w.BoundingBox.Bottom > reglas[0] && w.BoundingBox.Top < reglas[1]))
            {
                paginas.Add(pagina.Number);
            }
        }

        return paginas;
    }

    /// <summary>
    /// Las palabras con una raya encima: tachadas si pasa por la mitad de la letra y subrayadas si pasa justo debajo.
    /// </summary>
    public static (IReadOnlyList<string> Tachadas, IReadOnlyList<string> Subrayadas) Marcadas(byte[] pdf)
    {
        using var documento = PdfDocument.Open(pdf);
        var tachadas = new List<string>();
        var subrayadas = new List<string>();
        foreach (var pagina in documento.GetPages())
        {
            var rayas = pagina.Paths.Where(p => p.IsStroked).SelectMany(p => p).Select(s => s.GetBoundingRectangle()).OfType<PdfRectangle>()
                .Where(r => r.Height < 0.1).ToList();
            foreach (var letras in pagina.GetWords().Select(w => (w.Text, Caja: w.BoundingBox, Base: w.Letters[0].StartBaseLine.Y)))
            {
                var encima = rayas.Where(r => r.Left <= letras.Caja.Left + 1 && r.Right >= letras.Caja.Right - 1).Select(r => r.Bottom - letras.Base).ToList();
                if (encima.Any(d => d is > 1.5 and < 4.5))
                {
                    tachadas.Add(letras.Text);
                }

                if (encima.Any(d => d is > -2.5 and < -0.5))
                {
                    subrayadas.Add(letras.Text);
                }
            }
        }

        return (tachadas, subrayadas);
    }

    /// <summary>
    /// El aire entre el único tachado y las palabras de al lado, y el que hay entre dos palabras sin marca (<paramref name="normal"/> y la
    /// siguiente), en puntos. La raya sobresale de la palabra tachada: el aire se mide desde la raya.
    /// </summary>
    public static (double Antes, double Despues, double Normal) AireDelTachado(byte[] pdf, string izquierda, string derecha, string normal)
    {
        using var documento = PdfDocument.Open(pdf);
        foreach (var pagina in documento.GetPages())
        {
            var palabras = pagina.GetWords().ToList();
            var primera = palabras.FindIndex(p => p.Text == normal);
            if (primera < 0)
            {
                continue;
            }

            var renglon = palabras[primera].Letters[0].StartBaseLine.Y;
            var raya = pagina.Paths.Where(p => p.IsStroked).SelectMany(p => p).Select(s => s.GetBoundingRectangle()).OfType<PdfRectangle>()
                .Single(r => r.Height < 0.1 && r.Bottom - renglon is > 1.5 and < 4.5);
            // El cuadro de una letra no llega hasta su avance: el espacio normal se mide igual, de cuadro a cuadro.
            return (raya.Left - palabras.First(p => p.Text == izquierda).BoundingBox.Right, palabras.First(p => p.Text == derecha).BoundingBox.Left - raya.Right,
                palabras[primera + 1].BoundingBox.Left - palabras[primera].BoundingBox.Right);
        }

        throw new InvalidOperationException($"No está la palabra {normal}.");
    }

    public static (string? Titulo, string? Autor, string? Asunto) Metadatos(byte[] pdf)
    {
        using var documento = PdfDocument.Open(pdf);
        return (documento.Information.Title, documento.Information.Author, documento.Information.Subject);
    }

    /// <summary>Si el cuerpo de una respuesta es un PDF, su texto; si no, el cuerpo tal cual.</summary>
    public static async Task<string> TextoDeRespuestaAsync(HttpResponseMessage respuesta)
    {
        if (respuesta.Content.Headers.ContentType?.MediaType != "application/pdf")
        {
            return await respuesta.Content.ReadAsStringAsync();
        }

        return Texto(await respuesta.Content.ReadAsByteArrayAsync());
    }
}
