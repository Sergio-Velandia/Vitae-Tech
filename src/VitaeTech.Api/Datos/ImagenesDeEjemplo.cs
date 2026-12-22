using SkiaSharp;
using VitaeTech.Api.Informes;

namespace VitaeTech.Api.Datos;

/// <summary>
/// La foto y las evidencias del seed, dibujadas al sembrar: así no hay imágenes binarias en el repositorio ni fotos de
/// nadie. No llevan marcas ni logos.
/// </summary>
internal static class ImagenesDeEjemplo
{
    private static readonly SKColor Mesa = new(0xB9, 0xA5, 0x8A);
    private static readonly SKColor MesaOscura = new(0xA8, 0x93, 0x77);
    private static readonly SKColor Carcasa = new(0x2B, 0x2F, 0x36);
    private static readonly SKColor CarcasaClara = new(0x3C, 0x42, 0x4B);
    private static readonly SKColor Tecla = new(0x1A, 0x1D, 0x22);
    private static readonly SKColor Pantalla = new(0x25, 0x3A, 0x5E);

    /// <summary>Un portátil abierto sobre una mesa.</summary>
    public static byte[] FotoPortatil() => Dibujar(1600, 1200, SKEncodedImageFormat.Jpeg, lienzo =>
    {
        FondoMesa(lienzo, 1600, 1200, 760);

        // La pantalla.
        Caja(lienzo, 350, 150, 900, 590, Carcasa, 22);
        Caja(lienzo, 378, 178, 844, 520, Pantalla, 6);
        Caja(lienzo, 378, 662, 844, 36, new SKColor(0x18, 0x26, 0x3F));
        Caja(lienzo, 440, 235, 420, 300, new SKColor(0xEC, 0xEE, 0xF0), 6);
        Caja(lienzo, 440, 235, 420, 34, new SKColor(0xC9, 0xD0, 0xD8), 6);
        for (var i = 0; i < 6; i++)
        {
            Caja(lienzo, 465, 295 + (i * 36), 370 - (i % 3 * 70), 14, new SKColor(0xAE, 0xB6, 0xC0), 4);
        }

        // La base, en perspectiva, con el teclado y el panel táctil.
        Poligono(lienzo, CarcasaClara, (350, 745), (1250, 745), (1390, 1040), (210, 1040));
        Poligono(lienzo, Carcasa, (210, 1040), (1390, 1040), (1380, 1068), (220, 1068));
        for (var fila = 0; fila < 5; fila++)
        {
            float y = 768 + (fila * 32), margen = 400 - (fila * 14), ancho = 1600 - (2 * margen);
            for (var columna = 0; columna < 14; columna++)
            {
                Caja(lienzo, margen + (columna * ancho / 14), y, (ancho / 14) - 7, 25, Tecla, 4);
            }
        }

        Poligono(lienzo, new SKColor(0x4A, 0x51, 0x5C), (655, 942), (945, 942), (965, 1022), (635, 1022));
    });

    /// <summary>Dos módulos de memoria en sus ranuras, con el equipo abierto.</summary>
    public static byte[] FotoMemoria() => Dibujar(1600, 1200, SKEncodedImageFormat.Jpeg, lienzo =>
    {
        lienzo.Clear(Carcasa);
        Caja(lienzo, 90, 90, 1420, 1020, new SKColor(0x1D, 0x4D, 0x3A), 18);
        for (var i = 0; i < 26; i++)
        {
            Caja(lienzo, 150 + (i * 52), 1000, 26, 40, new SKColor(0x8D, 0x93, 0x9B), 3);
        }

        for (var modulo = 0; modulo < 2; modulo++)
        {
            float y = 220 + (modulo * 370);
            Caja(lienzo, 230, y - 24, 1140, 330, Tecla, 10);
            Caja(lienzo, 260, y, 1080, 260, new SKColor(0x20, 0x6B, 0x4C), 8);
            for (var chip = 0; chip < 8; chip++)
            {
                Caja(lienzo, 295 + (chip * 128), y + 45, 100, 130, new SKColor(0x15, 0x17, 0x1A), 4);
            }

            for (var contacto = 0; contacto < 64; contacto++)
            {
                Caja(lienzo, 280 + (contacto * 16.3f), y + 222, 9, 36, new SKColor(0xD0, 0xA8, 0x4A));
            }
        }
    });

    /// <summary>El informe de una prueba de memoria sin errores.</summary>
    public static byte[] CapturaPruebaMemoria() => Dibujar(1280, 720, SKEncodedImageFormat.Png, lienzo =>
    {
        lienzo.Clear(new SKColor(0xF6, 0xF6, 0xF4));
        Caja(lienzo, 0, 0, 1280, 64, CarcasaClara);
        Texto(lienzo, "Prueba de memoria (datos ficticios)", 32, 42, 26, SKColors.White, PapelPdf.SansSeminegrita);
        string[][] filas =
        [
            ["Memoria total", "16 384 MB"],
            ["Ranura 1", "8192 MB DDR4 3200"],
            ["Ranura 2", "8192 MB DDR4 3200"],
            ["Duración", "1 h 02 min"],
            ["Pasadas completas", "2"],
            ["Errores", "0"],
        ];
        for (var i = 0; i < filas.Length; i++)
        {
            float y = 110 + (i * 78);
            Caja(lienzo, 32, y, 1216, 66, SKColors.White, 6);
            Texto(lienzo, filas[i][0], 60, y + 42, 26, PapelPdf.TintaSecundaria, PapelPdf.Sans);
            Texto(lienzo, filas[i][1], 620, y + 42, 26, PapelPdf.Tinta, PapelPdf.Mono);
        }

        Texto(lienzo, "Resultado: la memoria pasó la prueba.", 32, 640, 30, PapelPdf.Tinta, PapelPdf.SansSeminegrita);
    });

    private static byte[] Dibujar(int ancho, int alto, SKEncodedImageFormat formato, Action<SKCanvas> dibujo)
    {
        using var superficie = SKSurface.Create(new SKImageInfo(ancho, alto));
        dibujo(superficie.Canvas);
        using var imagen = superficie.Snapshot();
        using var datos = imagen.Encode(formato, 85);
        return datos.ToArray();
    }

    private static void FondoMesa(SKCanvas lienzo, int ancho, int alto, float horizonte)
    {
        lienzo.Clear(new SKColor(0xDD, 0xDB, 0xD5));
        Caja(lienzo, 0, horizonte - 60, ancho, alto, Mesa);
        for (var y = horizonte; y < alto; y += 74)
        {
            Caja(lienzo, 0, y, ancho, 3, MesaOscura);
        }
    }

    private static void Caja(SKCanvas lienzo, float x, float y, float ancho, float alto, SKColor color, float radio = 0)
    {
        using var pintura = new SKPaint { Color = color, IsAntialias = true };
        lienzo.DrawRoundRect(x, y, ancho, alto, radio, radio, pintura);
    }

    private static void Poligono(SKCanvas lienzo, SKColor color, params (float X, float Y)[] puntos)
    {
        using var pintura = new SKPaint { Color = color, IsAntialias = true };
        using var trazo = new SKPathBuilder();
        trazo.MoveTo(puntos[0].X, puntos[0].Y);
        foreach (var (x, y) in puntos.Skip(1))
        {
            trazo.LineTo(x, y);
        }

        trazo.Close();
        using var forma = trazo.Detach();
        lienzo.DrawPath(forma, pintura);
    }

    private static void Texto(SKCanvas lienzo, string texto, float x, float y, float tamano, SKColor color, SKTypeface letra)
    {
        using var pintura = new SKPaint { Color = color, IsAntialias = true };
        using var fuente = new SKFont(letra, tamano);
        lienzo.DrawText(texto, x, y, SKTextAlign.Left, fuente, pintura);
    }
}
