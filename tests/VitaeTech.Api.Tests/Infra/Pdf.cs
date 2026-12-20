using UglyToad.PdfPig;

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
