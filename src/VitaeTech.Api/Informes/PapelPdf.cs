using System.Reflection;
using SkiaSharp;

namespace VitaeTech.Api.Informes;

/// <summary>
/// Lo común a los documentos impresos, la capa B de la identidad ("lo que se imprime y se firma"): hoja carta,
/// márgenes, tintas y fuentes. Los colores son los tokens de papel de CLAUDE.md; las fuentes, Instrument Sans e IBM Plex
/// Mono (OFL), y VT323 (OFL) solo para el nombre de la marca, incrustadas en el ensamblado y subconjuntadas en cada PDF.
/// </summary>
internal static class PapelPdf
{
    /// <summary>Carta (8,5 × 11 pulgadas), en puntos: el tamaño de hoja habitual en Colombia.</summary>
    public const float Ancho = 612f;

    public const float Alto = 792f;

    /// <summary>19 mm: deja holgura a los márgenes que la impresora no alcanza.</summary>
    public const float Margen = 54f;

    public const float AnchoUtil = Ancho - (2 * Margen);

    public static readonly SKColor Tinta = new(0x1A, 0x1C, 0x1F);
    public static readonly SKColor TintaSecundaria = new(0x4A, 0x4F, 0x57);

    /// <summary>--azul-vitae: tinta de los sellos y franja de la copia del cliente.</summary>
    public static readonly SKColor AzulVitae = new(0x00, 0x18, 0xA8);

    /// <summary>--rojo-consecutivo: solo el número de la orden.</summary>
    public static readonly SKColor RojoConsecutivo = new(0xB3, 0x26, 0x1E);

    /// <summary>Franja de la copia del técnico (la amarilla de siempre, más oscura): 4,97:1 sobre blanco.</summary>
    public static readonly SKColor FranjaTecnico = new(0x8F, 0x6A, 0x00);

    /// <summary>Franja de la copia de archivo (la rosada de siempre, más oscura): 6,44:1 sobre blanco.</summary>
    public static readonly SKColor FranjaArchivo = new(0xA3, 0x34, 0x6B);

    // La placa de la marca: --plata-media, --plata-borde y --plata-texto.
    public static readonly SKColor Plata = new(0xD9, 0xDE, 0xE4);
    public static readonly SKColor PlataBorde = new(0xAE, 0xB6, 0xC0);
    public static readonly SKColor PlataTexto = new(0x1B, 0x21, 0x29);

    public static SKTypeface Sans => Fuentes.Value.Sans;
    public static SKTypeface SansSeminegrita => Fuentes.Value.SansSeminegrita;
    public static SKTypeface Mono => Fuentes.Value.Mono;
    public static SKTypeface Marca => Fuentes.Value.Marca;

    private static readonly Lazy<(SKTypeface Sans, SKTypeface SansSeminegrita, SKTypeface Mono, SKTypeface Marca)> Fuentes = new(() =>
        (Cargar("InstrumentSans-Regular.ttf"), Cargar("InstrumentSans-SemiBold.ttf"), Cargar("IBMPlexMono-Medium.ttf"),
            Cargar("VT323-Regular.ttf")));

    private static SKTypeface Cargar(string archivo)
    {
        using var recurso = Assembly.GetExecutingAssembly().GetManifestResourceStream($"VitaeTech.Api.Fuentes.{archivo}")
            ?? throw new InvalidOperationException($"Falta la fuente incrustada {archivo}.");
        using var copia = new MemoryStream();
        recurso.CopyTo(copia);
        // SKData copia los bytes y el tipo de letra conserva su propia referencia: no depende del flujo, que se cierra aquí.
        using var datos = SKData.CreateCopy(copia.ToArray());
        return SKTypeface.FromData(datos) ?? throw new InvalidOperationException($"No se pudo leer la fuente {archivo}.");
    }
}

/// <summary>Los estilos de texto de los documentos. Cuerpo de 10 pt, legible impreso.</summary>
internal static class Estilos
{
    public static readonly Estilo Cuerpo = new(PapelPdf.Sans, 10f, PapelPdf.Tinta, 1.4f);
    public static readonly Estilo Agregado = new(PapelPdf.SansSeminegrita, 10f, PapelPdf.Tinta, 1.4f);
    public static readonly Estilo Secundario = new(PapelPdf.Sans, 8.5f, PapelPdf.TintaSecundaria, 1.4f);
    public static readonly Estilo Etiqueta = new(PapelPdf.SansSeminegrita, 8.5f, PapelPdf.TintaSecundaria, 1.4f);
    public static readonly Estilo Marca = new(PapelPdf.SansSeminegrita, 11f, PapelPdf.Tinta, 1.3f);
    public static readonly Estilo Titulo = new(PapelPdf.SansSeminegrita, 20f, PapelPdf.Tinta, 1.25f);
    public static readonly Estilo Seccion = new(PapelPdf.SansSeminegrita, 13f, PapelPdf.AzulVitae, 1.4f);
    public static readonly Estilo Subseccion = new(PapelPdf.SansSeminegrita, 10.5f, PapelPdf.Tinta, 1.4f);
    public static readonly Estilo Mono = new(PapelPdf.Mono, 9.5f, PapelPdf.Tinta, 1.47f);
    public static readonly Estilo MonoPequeno = new(PapelPdf.Mono, 8f, PapelPdf.AzulVitae, 1.4f);
    public static readonly Estilo MonoGrande = new(PapelPdf.Mono, 14f, PapelPdf.Tinta, 1.3f);
    public static readonly Estilo NombreMarca = new(PapelPdf.Marca, 23f, PapelPdf.AzulVitae, 1f);
    public static readonly Estilo PlacaMarca = new(PapelPdf.Mono, 11f, PapelPdf.PlataTexto, 1.3f);
    public static readonly Estilo Numero = new(PapelPdf.Mono, 18f, PapelPdf.RojoConsecutivo, 1.2f);
    public static readonly Estilo NumeroPequeno = new(PapelPdf.Mono, 10.5f, PapelPdf.RojoConsecutivo, 1.4f);
}
