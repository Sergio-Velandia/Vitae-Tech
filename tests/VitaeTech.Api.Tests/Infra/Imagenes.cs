using System.Buffers.Binary;
using System.Text;
using SkiaSharp;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>Imágenes de prueba hechas a mano: con EXIF, con cabeceras infladas o de un tamaño dado.</summary>
public static class Imagenes
{
    /// <summary>Texto que se mete en el EXIF para comprobar que la API lo borra.</summary>
    public const string CentinelaExif = "CENTINELA-EXIF-DESCRIPCION";

    /// <summary>Una imagen con la mitad izquierda roja y la derecha azul.</summary>
    public static byte[] DosColores(int ancho, int alto, SKEncodedImageFormat formato = SKEncodedImageFormat.Png)
    {
        using var bitmap = new SKBitmap(ancho, alto);
        using (var lienzo = new SKCanvas(bitmap))
        {
            using var rojo = new SKPaint { Color = SKColors.Red };
            using var azul = new SKPaint { Color = SKColors.Blue };
            lienzo.DrawRect(0, 0, ancho / 2f, alto, rojo);
            lienzo.DrawRect(ancho / 2f, 0, ancho / 2f, alto, azul);
        }

        using var datos = bitmap.Encode(formato, 90);
        return datos.ToArray();
    }

    /// <summary>
    /// Un JPEG con un segmento EXIF que trae la orientación, una descripción centinela y coordenadas GPS, como las que
    /// deja un celular.
    /// </summary>
    public static byte[] JpegConExif(int ancho, int alto, ushort orientacion)
    {
        var jpeg = DosColores(ancho, alto, SKEncodedImageFormat.Jpeg);
        var exif = Exif(orientacion);
        var segmento = new byte[4 + exif.Length];
        segmento[0] = 0xFF;
        segmento[1] = 0xE1;
        BinaryPrimitives.WriteUInt16BigEndian(segmento.AsSpan(2), (ushort)(exif.Length + 2));
        exif.CopyTo(segmento, 4);
        // Va justo después del SOI (FF D8).
        return [.. jpeg[..2], .. segmento, .. jpeg[2..]];
    }

    /// <summary>
    /// Un PNG que declara <paramref name="ancho"/> × <paramref name="alto"/> pero apenas pesa unos bytes: sirve para
    /// comprobar que el tamaño se revisa antes de descomprimir.
    /// </summary>
    public static byte[] PngSoloCabecera(int ancho, int alto)
    {
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, ancho);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), alto);
        ihdr[8] = 8; // bits por canal
        ihdr[9] = 2; // RGB
        using var salida = new MemoryStream();
        salida.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Fragmento(salida, "IHDR", ihdr);
        Fragmento(salida, "IDAT", [0x78, 0x9C, 0x03, 0x00, 0x00, 0x00, 0x00, 0x01]);
        Fragmento(salida, "IEND", []);
        return salida.ToArray();
    }

    /// <summary>El TIFF del EXIF, en little endian: IFD0 con orientación, descripción y puntero al IFD del GPS.</summary>
    private static byte[] Exif(ushort orientacion)
    {
        var descripcion = Encoding.ASCII.GetBytes(CentinelaExif + "\0");
        const int ifd0 = 8;
        const int entradas0 = 3;
        var finIfd0 = ifd0 + 2 + (entradas0 * 12) + 4;
        var desDescripcion = finIfd0;
        var ifdGps = desDescripcion + descripcion.Length + (descripcion.Length % 2);
        const int entradasGps = 2;
        var desLatitud = ifdGps + 2 + (entradasGps * 12) + 4;
        var tiff = new byte[desLatitud + 24];
        var t = tiff.AsSpan();
        "II"u8.CopyTo(t);
        BinaryPrimitives.WriteUInt16LittleEndian(t[2..], 42);
        BinaryPrimitives.WriteUInt32LittleEndian(t[4..], ifd0);

        BinaryPrimitives.WriteUInt16LittleEndian(t[ifd0..], entradas0);
        Entrada(t, ifd0 + 2, 0x010E, 2, (uint)descripcion.Length, (uint)desDescripcion); // ImageDescription
        Entrada(t, ifd0 + 14, 0x0112, 3, 1, orientacion); // Orientation
        Entrada(t, ifd0 + 26, 0x8825, 4, 1, (uint)ifdGps); // GPSInfo
        descripcion.CopyTo(t[desDescripcion..]);

        BinaryPrimitives.WriteUInt16LittleEndian(t[ifdGps..], entradasGps);
        Entrada(t, ifdGps + 2, 0x0001, 2, 2, 'N'); // GPSLatitudeRef
        Entrada(t, ifdGps + 14, 0x0002, 5, 3, (uint)desLatitud); // GPSLatitude
        uint[] latitud = [4, 1, 36, 1, 30, 1]; // 4° 36' 30": ficticia
        for (var i = 0; i < latitud.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(t[(desLatitud + (i * 4))..], latitud[i]);
        }

        return [.. "Exif\0\0"u8, .. tiff];
    }

    private static void Entrada(Span<byte> t, int en, ushort etiqueta, ushort tipo, uint cantidad, uint valor)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(t[en..], etiqueta);
        BinaryPrimitives.WriteUInt16LittleEndian(t[(en + 2)..], tipo);
        BinaryPrimitives.WriteUInt32LittleEndian(t[(en + 4)..], cantidad);
        BinaryPrimitives.WriteUInt32LittleEndian(t[(en + 8)..], valor);
    }

    private static void Fragmento(Stream salida, string tipo, byte[] datos)
    {
        Span<byte> numero = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(numero, datos.Length);
        salida.Write(numero);
        byte[] conTipo = [.. Encoding.ASCII.GetBytes(tipo), .. datos];
        salida.Write(conTipo);
        BinaryPrimitives.WriteUInt32BigEndian(numero, Crc32(conTipo));
        salida.Write(numero);
    }

    /// <summary>El CRC-32 de los fragmentos PNG (polinomio 0xEDB88320).</summary>
    private static uint Crc32(ReadOnlySpan<byte> datos)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in datos)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
