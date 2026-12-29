using Net.Codecrete.QrCodeGenerator;
using SkiaSharp;

namespace VitaeTech.Api.Informes;

/// <summary>Las piezas que comparten los documentos: la marca, los datos del técnico, el QR y el texto con diferencias marcadas.</summary>
internal static class PiezasPdf
{
    public const float AltoMarca = 20;

    /// <summary>La marca como en el encabezado de la app: la placa plateada con "VT" y el nombre, aquí en azul sobre el papel.</summary>
    public static void DibujarMarca(SKCanvas lienzo, float x, float y)
    {
        var placa = SKRect.Create(x, y, 36, AltoMarca);
        using (var pintura = new SKPaint { Color = PapelPdf.Plata, IsAntialias = true })
        {
            lienzo.DrawRoundRect(placa, 1.5f, 1.5f, pintura);
            pintura.Color = PapelPdf.PlataTexto;
            lienzo.DrawCircle(placa.Left + 5, placa.MidY, 1.1f, pintura);
            lienzo.DrawCircle(placa.Right - 5, placa.MidY, 1.1f, pintura);
            pintura.Color = PapelPdf.PlataBorde;
            pintura.IsStroke = true;
            pintura.StrokeWidth = 0.75f;
            lienzo.DrawRoundRect(placa, 1.5f, 1.5f, pintura);
        }

        Estilos.PlacaMarca.Dibujar(lienzo, "VT", placa.MidX, y + ((AltoMarca - Estilos.PlacaMarca.AltoLinea) / 2), SKTextAlign.Center);
        Estilos.NombreMarca.Dibujar(lienzo, "Vitae Tech", placa.Right + 8, y + ((AltoMarca - Estilos.NombreMarca.AltoLinea) / 2));
    }

    /// <summary>
    /// Quién presta el servicio: nombre comercial, teléfono, correo y NIT/RUT si lo hay, en líneas que no pasan de
    /// <paramref name="ancho"/>. Teléfono y correo van juntos y se parten solo si no caben.
    /// </summary>
    public static List<(string Texto, Estilo Estilo)> Tecnico(OpcionesTecnico tecnico, float ancho)
    {
        var contacto = new List<string> { $"Teléfono: {tecnico.Telefono.Trim()}. Correo: {tecnico.Correo.Trim()}" };
        if (!string.IsNullOrWhiteSpace(tecnico.Nit))
        {
            contacto.Add($"NIT/RUT: {tecnico.Nit.Trim()}");
        }

        return
        [
            .. Estilos.Marca.Envolver(tecnico.NombreComercial.Trim(), ancho).Select(l => (l, Estilos.Marca)),
            .. contacto.SelectMany(c => Estilos.Secundario.Envolver(c, ancho)).Select(l => (l, Estilos.Secundario)),
        ];
    }

    /// <summary>
    /// El QR en trazos, no como imagen, para que se imprima nítido. Quien lo llama deja libre alrededor la zona
    /// silenciosa del estándar: cuatro módulos.
    /// </summary>
    public static void Qr(SKCanvas lienzo, QrCode qr, float x, float y, float lado)
    {
        using var pintura = new SKPaint { Color = PapelPdf.Tinta, IsAntialias = false };
        var modulo = lado / qr.Size;
        for (var fila = 0; fila < qr.Size; fila++)
        {
            for (var columna = 0; columna < qr.Size; columna++)
            {
                var inicio = columna;
                while (columna < qr.Size && qr.GetModule(columna, fila))
                {
                    columna++;
                }

                if (columna > inicio)
                {
                    lienzo.DrawRect(SKRect.Create(x + (inicio * modulo), y + (fila * modulo), (columna - inicio) * modulo, modulo), pintura);
                }
            }
        }
    }

    /// <summary>
    /// Parte en líneas un texto cuyas palabras llevan una marca. Respeta los saltos de línea y parte por caracteres la
    /// palabra que sola no cabe, como <see cref="Estilo.Envolver"/>.
    /// </summary>
    public static List<List<(string Palabra, Marca Marca)>> EnvolverMarcado(IEnumerable<(string Texto, Marca Marca)> palabras, float ancho)
    {
        var lineas = new List<List<(string, Marca)>> { new() };
        var usado = 0f;
        foreach (var (texto, marca) in palabras)
        {
            var estilo = EstiloDe(marca);
            foreach (var pedazo in estilo.Envolver(texto.Trim(), ancho))
            {
                var medida = estilo.Medir(pedazo);
                var espacio = lineas[^1].Count > 0 ? Separacion(lineas[^1][^1].Item2, marca) : 0;
                if (lineas[^1].Count > 0 && usado + espacio + medida > ancho)
                {
                    lineas.Add([]);
                }

                usado = lineas[^1].Count == 0 ? medida : usado + espacio + medida;
                lineas[^1].Add((pedazo, marca));
            }

            if (texto.TrimStart().Contains('\n', StringComparison.Ordinal))
            {
                lineas.Add([]);
            }
        }

        if (lineas.Count > 1 && lineas[^1].Count == 0)
        {
            lineas.RemoveAt(lineas.Count - 1);
        }

        return lineas;
    }

    /// <summary>
    /// Una línea con marcas: lo quitado va tachado; lo agregado, en negrita y subrayado. Se distingue por la forma y no
    /// por el color, así que sirve en una impresión en blanco y negro.
    /// </summary>
    public static void DibujarMarcado(SKCanvas lienzo, List<(string Palabra, Marca Marca)> linea, float x, float y)
    {
        for (var i = 0; i < linea.Count;)
        {
            var marca = linea[i].Marca;
            var estilo = EstiloDe(marca);
            // Las palabras seguidas con la misma marca van juntas: una sola raya, sin cortes en los espacios.
            var tramo = string.Join(' ', linea.Skip(i).TakeWhile(p => p.Marca == marca).Select(p => p.Palabra));
            i += linea.Skip(i).TakeWhile(p => p.Marca == marca).Count();
            estilo.Dibujar(lienzo, tramo, x, y);
            var medida = estilo.Medir(tramo);
            if (marca != Marca.Igual)
            {
                // El tachado sobresale a los lados y va más arriba que el travesaño de un 4 o de una e: si no, no se vería.
                var (alto, sobra) = marca == Marca.Quitado ? (-0.36f, 1.3f) : (0.17f, 0f);
                Lineas.Horizontal(lienzo, estilo.LineaBase(y) + (alto * estilo.Tamano), x - sobra, x + medida + sobra, 0.9f, PapelPdf.Tinta);
            }

            x += medida + (i < linea.Count ? Separacion(marca, linea[i].Marca) : 0);
        }
    }

    /// <summary>
    /// El espacio entre dos palabras. Junto a algo tachado es mayor: la raya sobresale y, en un espacio normal, lo llenaba y unía las
    /// palabras ("tiene4GB").
    /// </summary>
    private static float Separacion(Marca una, Marca otra) =>
        Estilos.Cuerpo.Medir("a a") - (2 * Estilos.Cuerpo.Medir("a")) + (una != otra && (una == Marca.Quitado || otra == Marca.Quitado) ? 2.6f : 0);

    private static Estilo EstiloDe(Marca marca) => marca == Marca.Agregado ? Estilos.Agregado : Estilos.Cuerpo;
}
