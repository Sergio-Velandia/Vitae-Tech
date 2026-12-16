using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Net.Codecrete.QrCodeGenerator;

namespace VitaeTech.Api.Inventario;

/// <summary>
/// Etiqueta de activo (concepto A): placa plateada de 60 × 30 mm con el QR, el código VT y el serial o código
/// interno. No lleva ningún otro dato del equipo ni del cliente: va pegada al equipo y cualquiera puede leerla.
/// Los textos fijos van como trazos (<see cref="TrazosEtiqueta"/>); solo se incrusta IBM Plex Mono para los textos
/// que cambian por equipo.
/// </summary>
internal static class EtiquetaActivo
{
    private static readonly XNamespace _svg = "http://www.w3.org/2000/svg";

    // Paleta plata (CLAUDE.md): solo existe en la etiqueta de activo.
    private const string PlataClara = "#E8ECF0";
    private const string PlataMedia = "#D9DEE4";
    private const string PlataOscura = "#C9D0D8";
    private const string PlataBorde = "#AEB6C0";
    private const string Texto = "#1B2129";

    private const string FamiliaMono = "Vitae Plex Mono";
    private const double AnchoMono = 0.6; // IBM Plex Mono: 600 unidades por em en todos los caracteres.
    private const double ColumnaX = 300;
    private const double ColumnaAncho = 280;
    private const int MargenQr = 4; // Zona silenciosa que exige el estándar QR, en módulos.

    private static readonly Lazy<string> _fuenteMono = new(() =>
    {
        using var recurso = typeof(EtiquetaActivo).Assembly.GetManifestResourceStream("VitaeTech.Api.ibm-plex-mono-500.woff2")
            ?? throw new InvalidOperationException("Falta el recurso incrustado ibm-plex-mono-500.woff2.");
        using var memoria = new MemoryStream();
        recurso.CopyTo(memoria);
        return Convert.ToBase64String(memoria.ToArray());
    });

    /// <summary>Lo que codifica el QR: la página del equipo en el frontend. Pide sesión y respeta el rol.</summary>
    public static string UrlDelEquipo(string urlApp, string codigoVt) =>
        $"{urlApp.TrimEnd('/')}/equipos/{Uri.EscapeDataString(codigoVt)}";

    public static string Generar(string urlApp, string codigoVt, string? serial, string? codigoInterno)
    {
        var codigo = Limpiar(codigoVt);
        var identificacion = serial is not null ? $"Serial {Limpiar(serial)}" : $"Código interno {Limpiar(codigoInterno ?? string.Empty)}";
        var qr = QrCode.EncodeText(UrlDelEquipo(urlApp, codigoVt), QrCode.Ecc.Quartile);

        var (tamanoCodigo, textoCodigo) = Ajustar(codigo, maximo: 44, minimo: 24);
        var (tamanoId, textoId) = Ajustar(identificacion, maximo: 21, minimo: 13);

        var raiz = new XElement(_svg + "svg",
            new XAttribute("width", "60mm"), new XAttribute("height", "30mm"), new XAttribute("viewBox", "0 0 600 300"),
            new XAttribute("role", "img"), new XAttribute("aria-labelledby", "titulo"),
            new XElement(_svg + "title", new XAttribute("id", "titulo"),
                $"Etiqueta de activo de Vitae Tech. Código {codigo}. {identificacion}."),
            new XElement(_svg + "style",
                $"@font-face{{font-family:\"{FamiliaMono}\";src:url(data:font/woff2;base64,{_fuenteMono.Value}) format(\"woff2\");font-weight:500}}"
                + $".mono{{font-family:\"{FamiliaMono}\",\"IBM Plex Mono\",monospace;font-weight:500;fill:{Texto}}}"),
            new XElement(_svg + "defs",
                new XElement(_svg + "linearGradient", new XAttribute("id", "plata"),
                    new XAttribute("x1", "0"), new XAttribute("y1", "0"), new XAttribute("x2", "1"), new XAttribute("y2", "1"),
                    Parada("0", PlataClara), Parada("0.45", PlataMedia), Parada("1", PlataOscura))),
            new XElement(_svg + "rect", new XAttribute("x", "2"), new XAttribute("y", "2"),
                new XAttribute("width", "596"), new XAttribute("height", "296"), new XAttribute("rx", "16"),
                new XAttribute("fill", "url(#plata)"), new XAttribute("stroke", PlataBorde), new XAttribute("stroke-width", "3")),
            Qr(qr),
            Trazo(TrazosEtiqueta.VitaeTech, x: ColumnaX, y: 64, tamano: 34),
            Trazo(TrazosEtiqueta.ActivoInventariado, x: ColumnaX, y: 98, tamano: 22),
            new XElement(_svg + "line", new XAttribute("x1", N(ColumnaX)), new XAttribute("y1", "120"),
                new XAttribute("x2", N(ColumnaX + ColumnaAncho)), new XAttribute("y2", "120"),
                new XAttribute("stroke", PlataBorde), new XAttribute("stroke-width", "2")),
            Mono("codigo", textoCodigo, y: 186, tamanoCodigo),
            Mono("identificacion", textoId, y: 236, tamanoId));

        return raiz.ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>Cuadrícula del QR con su zona silenciosa, en unidades de módulo (un trazo por tramo horizontal).</summary>
    private static XElement Qr(QrCode qr)
    {
        var lado = qr.Size + 2 * MargenQr;
        var trazo = new StringBuilder();
        for (var y = 0; y < qr.Size; y++)
        {
            for (var x = 0; x < qr.Size;)
            {
                if (!qr.GetModule(x, y))
                {
                    x++;
                    continue;
                }

                var inicio = x;
                while (x < qr.Size && qr.GetModule(x, y))
                {
                    x++;
                }

                var largo = x - inicio;
                trazo.Append(CultureInfo.InvariantCulture, $"M{inicio + MargenQr} {y + MargenQr}h{largo}v1h-{largo}z");
            }
        }

        return new XElement(_svg + "svg", new XAttribute("id", "qr"),
            new XAttribute("x", "16"), new XAttribute("y", "16"), new XAttribute("width", "268"), new XAttribute("height", "268"),
            new XAttribute("viewBox", $"0 0 {lado} {lado}"), new XAttribute("shape-rendering", "crispEdges"),
            new XElement(_svg + "rect", new XAttribute("width", lado), new XAttribute("height", lado),
                new XAttribute("rx", "1.5"), new XAttribute("fill", PlataClara)),
            new XElement(_svg + "path", new XAttribute("fill", Texto), new XAttribute("d", trazo.ToString())));
    }

    private static XElement Trazo(string d, double x, double y, double tamano) =>
        new(_svg + "path", new XAttribute("fill", Texto), new XAttribute("d", d),
            new XAttribute("transform", $"translate({N(x)} {N(y)}) scale({N(tamano / 1000)} {N(-tamano / 1000)})"));

    private static XElement Mono(string id, string texto, double y, double tamano) =>
        new(_svg + "text", new XAttribute("id", id), new XAttribute("class", "mono"),
            new XAttribute("x", N(ColumnaX)), new XAttribute("y", N(y)), new XAttribute("font-size", N(tamano)), texto);

    private static XElement Parada(string desplazamiento, string color) =>
        new(_svg + "stop", new XAttribute("offset", desplazamiento), new XAttribute("stop-color", color));

    /// <summary>
    /// Achica la letra hasta <paramref name="minimo"/> para que el texto quepa en la columna; si aun así no cabe, lo
    /// recorta con "…". El ancho se calcula exacto porque la fuente es monoespaciada.
    /// </summary>
    private static (double Tamano, string Texto) Ajustar(string texto, double maximo, double minimo)
    {
        var tamano = Math.Clamp(ColumnaAncho / (texto.Length * AnchoMono), minimo, maximo);
        // El margen evita que un redondeo (10,9999 en lugar de 11) recorte un texto que cabe justo.
        var caben = (int)Math.Floor((ColumnaAncho / (tamano * AnchoMono)) + 1e-9);
        return (tamano, texto.Length <= caben ? texto : string.Concat(texto.AsSpan(0, caben - 1), "…"));
    }

    /// <summary>Quita caracteres que no pueden ir en un XML (por ejemplo, de control).</summary>
    private static string Limpiar(string texto) => new([.. texto.Trim().Where(XmlConvert.IsXmlChar)]);

    private static string N(double valor) => Math.Round(valor, 4).ToString(CultureInfo.InvariantCulture);
}
