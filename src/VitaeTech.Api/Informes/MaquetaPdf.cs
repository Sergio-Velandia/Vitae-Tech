using System.Globalization;
using System.Text;
using SkiaSharp;

namespace VitaeTech.Api.Informes;

/// <summary>
/// Un estilo de texto: fuente, tamaño, color e interlineado. Sabe medir, partir en líneas y dibujar, porque SkiaSharp
/// no trae maquetación de párrafos.
/// </summary>
internal sealed class Estilo(SKTypeface fuente, float tamano, SKColor color, float interlineado)
{
    public float Tamano => tamano;

    public SKColor Color => color;

    public float AltoLinea => tamano * interlineado;

    public SKFont NuevaFuente() => new(fuente, tamano) { Subpixel = true, LinearMetrics = true, Edging = SKFontEdging.Antialias };

    public float Medir(string texto)
    {
        using var f = NuevaFuente();
        return f.MeasureText(Limpiar(texto));
    }

    /// <summary>
    /// Deja el texto listo para esta fuente: forma compuesta (NFC, así "ó" es un solo carácter y se extrae bien), sin
    /// caracteres de control ni de formato, y con "?" en lugar de lo que la fuente no tiene (emojis, otros alfabetos).
    /// Conserva los saltos de línea.
    /// </summary>
    public string Limpiar(string texto)
    {
        using var f = NuevaFuente();
        var limpio = new StringBuilder(texto.Length);
        foreach (var caracter in texto.Normalize(NormalizationForm.FormC).Replace("\r\n", "\n", StringComparison.Ordinal).EnumerateRunes())
        {
            if (caracter.Value == '\n')
            {
                limpio.Append('\n');
            }
            else if (Rune.GetUnicodeCategory(caracter) == UnicodeCategory.Format)
            {
                // Uniones y espacios de ancho cero: no se ven ni se imprimen.
            }
            else if (Rune.IsControl(caracter) || Rune.IsWhiteSpace(caracter))
            {
                limpio.Append(' ');
            }
            else
            {
                limpio.Append(f.ContainsGlyph(caracter.Value) ? caracter.ToString() : "?");
            }
        }

        return limpio.ToString();
    }

    /// <summary>
    /// Parte el texto en líneas de máximo <paramref name="ancho"/> puntos: por palabras, y por caracteres una palabra
    /// que sola no cabe (un enlace largo, por ejemplo). Cada salto de línea del texto inicia una línea.
    /// </summary>
    public List<string> Envolver(string texto, float ancho)
    {
        using var f = NuevaFuente();
        var lineas = new List<string>();
        foreach (var parrafo in Limpiar(texto).Split('\n'))
        {
            var actual = new StringBuilder();
            foreach (var palabra in parrafo.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidata = actual.Length == 0 ? palabra : $"{actual} {palabra}";
                if (f.MeasureText(candidata) <= ancho)
                {
                    actual.Clear().Append(candidata);
                    continue;
                }

                if (actual.Length > 0)
                {
                    lineas.Add(actual.ToString());
                    actual.Clear();
                }

                actual.Append(PartirPalabra(palabra, f, ancho, lineas));
            }

            lineas.Add(actual.ToString());
        }

        return lineas;
    }

    /// <summary>Agrega a <paramref name="lineas"/> los pedazos llenos de la palabra y devuelve el resto.</summary>
    private static string PartirPalabra(string palabra, SKFont f, float ancho, List<string> lineas)
    {
        var pedazo = new StringBuilder();
        var elementos = StringInfo.GetTextElementEnumerator(palabra);
        while (elementos.MoveNext())
        {
            var elemento = elementos.GetTextElement();
            if (pedazo.Length > 0 && f.MeasureText(pedazo + elemento) > ancho)
            {
                lineas.Add(pedazo.ToString());
                pedazo.Clear();
            }

            pedazo.Append(elemento);
        }

        return pedazo.ToString();
    }

    /// <summary>Dibuja una línea con su borde superior en <paramref name="arriba"/>.</summary>
    public void Dibujar(SKCanvas lienzo, string texto, float x, float arriba, SKTextAlign alineacion = SKTextAlign.Left,
        SKColor? otroColor = null)
    {
        using var f = NuevaFuente();
        using var pintura = new SKPaint { Color = otroColor ?? color, IsAntialias = true };
        var linea = Limpiar(texto).Replace('\n', ' ');
        lienzo.DrawText(linea, x, LineaBase(arriba), alineacion, f, pintura);
    }

    /// <summary>La línea base que centra el alto de la fuente dentro del alto de línea.</summary>
    public float LineaBase(float arriba)
    {
        using var f = NuevaFuente();
        var m = f.Metrics;
        return arriba + ((AltoLinea - (m.Descent - m.Ascent)) / 2) - m.Ascent;
    }
}

/// <summary>
/// Maquetación por flujo: el contenido se agrega de arriba abajo y pasa solo a la página siguiente cuando no cabe.
/// Cada página guarda sus operaciones de dibujo; el marco (encabezado y pie, con "página n de total") se dibuja al
/// final, cuando ya se sabe cuántas páginas hay.
/// </summary>
internal sealed class MaquetaPdf
{
    private readonly List<List<Action<SKCanvas>>> paginas = [];
    private readonly float arribaPrimera;
    private readonly float arribaSiguientes;
    private readonly Action<SKCanvas, int, int>? marco;
    private float arribaActual;

    /// <param name="arribaPrimera">Dónde empieza el contenido en la primera página.</param>
    /// <param name="arribaSiguientes">Dónde empieza en las demás (debajo del encabezado corto).</param>
    /// <param name="abajo">Dónde termina el contenido (encima del pie).</param>
    /// <param name="marco">Dibuja el encabezado y el pie de una página: lienzo, número de página y total.</param>
    public MaquetaPdf(float arribaPrimera, float arribaSiguientes, float abajo, Action<SKCanvas, int, int>? marco)
    {
        this.arribaPrimera = arribaPrimera;
        this.arribaSiguientes = arribaSiguientes;
        this.marco = marco;
        Abajo = abajo;
        NuevaPagina();
    }

    public float Y { get; private set; }

    public float Abajo { get; }

    public int Paginas => paginas.Count;

    /// <summary>Lo que encabeza cada página nueva mientras un bloque largo siga: "Servicio N.º 000012, continuación". Null, nada.</summary>
    public (float Alto, Action<SKCanvas, float> Dibujar)? Continuacion { get; set; }

    /// <summary>Si la página actual todavía no tiene contenido.</summary>
    public bool AlComienzo => Y <= arribaActual;

    public void NuevaPagina()
    {
        paginas.Add([]);
        arribaActual = paginas.Count == 1 ? arribaPrimera : arribaSiguientes;
        if (Continuacion is { } continuacion)
        {
            var arriba = arribaActual;
            paginas[^1].Add(lienzo => continuacion.Dibujar(lienzo, arriba));
            // Cuenta como el borde de la página: con solo este título, la página sigue vacía.
            arribaActual += continuacion.Alto;
        }

        Y = arribaActual;
    }

    /// <summary>
    /// Pasa a la página siguiente si <paramref name="alto"/> no cabe. Si ya está al comienzo de una página, no pasa: un
    /// bloque más alto que la página se dibuja igual y no queda en un ciclo sin fin.
    /// </summary>
    public void Asegurar(float alto)
    {
        if (Y + alto > Abajo && Y > arribaActual)
        {
            NuevaPagina();
        }
    }

    /// <summary>Espacio vertical; al final de una página no se arrastra a la siguiente.</summary>
    public void Espacio(float alto) => Y = Math.Min(Y + alto, Abajo);

    /// <summary>Un bloque de alto fijo; <paramref name="dibujar"/> recibe el lienzo y el borde superior del bloque.</summary>
    public void Bloque(float alto, Action<SKCanvas, float> dibujar)
    {
        Asegurar(alto);
        var y = Y;
        paginas[^1].Add(lienzo => dibujar(lienzo, y));
        Y += alto;
    }

    /// <summary>Un bloque pegado al final de la última página (las firmas), o al final de una página nueva si no cabe.</summary>
    public void AlFinal(float alto, Action<SKCanvas, float> dibujar)
    {
        if (Y + alto > Abajo)
        {
            NuevaPagina();
        }

        var y = Abajo - alto;
        paginas[^1].Add(lienzo => dibujar(lienzo, y));
        Y = Abajo;
    }

    /// <summary>Un párrafo que se parte en líneas y, si hace falta, entre páginas.</summary>
    public void Texto(string texto, Estilo estilo, float sangria = 0)
    {
        foreach (var linea in estilo.Envolver(texto, PapelPdf.AnchoUtil - sangria))
        {
            Bloque(estilo.AltoLinea, (lienzo, y) => estilo.Dibujar(lienzo, linea, PapelPdf.Margen + sangria, y));
        }
    }

    /// <summary>
    /// Un dato con su etiqueta encima: "Diagnóstico" y luego el texto. La etiqueta no queda sola al pie de una página.
    /// Si el valor está vacío no se dibuja nada. Sin etiqueta, va solo el texto: cuando el título de encima ya dice lo mismo.
    /// </summary>
    public void Campo(string? etiqueta, string? valor, float sangria = 0, Estilo? estilo = null)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return;
        }

        estilo ??= Estilos.Cuerpo;
        var lineas = estilo.Envolver(valor.Trim(), PapelPdf.AnchoUtil - sangria);
        Asegurar((etiqueta is null ? 0 : Estilos.Etiqueta.AltoLinea) + (Math.Min(2, lineas.Count) * estilo.AltoLinea));
        if (etiqueta is not null)
        {
            Texto(etiqueta, Estilos.Etiqueta, sangria);
        }

        foreach (var linea in lineas)
        {
            Bloque(estilo.AltoLinea, (lienzo, y) => estilo.Dibujar(lienzo, linea, PapelPdf.Margen + sangria, y));
        }

        Espacio(4);
    }

    /// <summary>Una fila de tabla de dos columnas: etiqueta a la izquierda y valor a la derecha. Vacía, no se dibuja.</summary>
    public void Fila(string etiqueta, string? valor, Estilo? estilo = null, float anchoEtiqueta = 140, float sangria = 0)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return;
        }

        estilo ??= Estilos.Cuerpo;
        var anchoValor = PapelPdf.AnchoUtil - sangria - anchoEtiqueta;
        var lineasEtiqueta = Estilos.Etiqueta.Envolver(etiqueta, anchoEtiqueta - 10);
        var lineasValor = estilo.Envolver(valor.Trim(), anchoValor);
        var alto = Math.Max(lineasEtiqueta.Count * Estilos.Etiqueta.AltoLinea, lineasValor.Count * estilo.AltoLinea);
        var desfaseEtiqueta = (estilo.AltoLinea - Estilos.Etiqueta.AltoLinea) / 2;
        Bloque(alto + 3, (lienzo, y) =>
        {
            for (var i = 0; i < lineasEtiqueta.Count; i++)
            {
                Estilos.Etiqueta.Dibujar(lienzo, lineasEtiqueta[i], PapelPdf.Margen + sangria, y + desfaseEtiqueta + (i * Estilos.Etiqueta.AltoLinea));
            }

            for (var i = 0; i < lineasValor.Count; i++)
            {
                estilo.Dibujar(lienzo, lineasValor[i], PapelPdf.Margen + sangria + anchoEtiqueta, y + (i * estilo.AltoLinea));
            }
        });
    }

    /// <summary>
    /// Datos cortos en dos columnas, de izquierda a derecha, como en la ficha de la app. Los vacíos no se dibujan, y uno largo toma el
    /// ancho completo para no estirar la columna.
    /// </summary>
    public void DosColumnas(params (string Etiqueta, string? Valor, Estilo? Estilo)[] datos)
    {
        const float separacion = 20, anchoEtiqueta = 104, columna = (PapelPdf.AnchoUtil - separacion) / 2;
        const int maximoLineas = 3;
        var fila = new List<(List<string> Etiqueta, List<string> Valor, Estilo Estilo)>();
        void Dibujar()
        {
            if (fila.Count == 0)
            {
                return;
            }

            var celdas = fila.ToList();
            fila.Clear();
            var alto = celdas.Max(c => Math.Max(c.Etiqueta.Count * Estilos.Etiqueta.AltoLinea, c.Valor.Count * c.Estilo.AltoLinea));
            Bloque(alto + 3, (lienzo, y) =>
            {
                for (var i = 0; i < celdas.Count; i++)
                {
                    var (etiqueta, valor, estilo) = celdas[i];
                    var x = PapelPdf.Margen + (i * (columna + separacion));
                    for (var n = 0; n < etiqueta.Count; n++)
                    {
                        Estilos.Etiqueta.Dibujar(lienzo, etiqueta[n], x, y + ((estilo.AltoLinea - Estilos.Etiqueta.AltoLinea) / 2) + (n * Estilos.Etiqueta.AltoLinea));
                    }

                    for (var n = 0; n < valor.Count; n++)
                    {
                        estilo.Dibujar(lienzo, valor[n], x + anchoEtiqueta, y + (n * estilo.AltoLinea));
                    }
                }
            });
        }

        foreach (var (etiqueta, valor, otroEstilo) in datos.Where(d => !string.IsNullOrWhiteSpace(d.Valor)))
        {
            var estilo = otroEstilo ?? Estilos.Cuerpo;
            var lineas = estilo.Envolver(valor!.Trim(), columna - anchoEtiqueta);
            if (lineas.Count > maximoLineas)
            {
                Dibujar();
                Fila(etiqueta, valor, estilo, anchoEtiqueta);
                continue;
            }

            fila.Add((Estilos.Etiqueta.Envolver(etiqueta, anchoEtiqueta - 6), lineas, estilo));
            if (fila.Count == 2)
            {
                Dibujar();
            }
        }

        Dibujar();
    }

    /// <summary>
    /// Un campo corregido: cómo estaba y cómo quedó, con las palabras que cambiaron marcadas. Va línea por línea, no en un
    /// solo bloque como <see cref="Fila"/>, porque dos textos largos no caben en una página.
    /// </summary>
    public void FilaCorregida(string etiqueta, IEnumerable<(string, Marca)> antes, IEnumerable<(string, Marca)> ahora)
    {
        const float anchoEtiqueta = 140;
        var etiquetas = Estilos.Etiqueta.Envolver(etiqueta, anchoEtiqueta - 10);
        var lineas = PiezasPdf.EnvolverMarcado(antes.Prepend(("Antes:", Marca.Igual)), PapelPdf.AnchoUtil - anchoEtiqueta)
            .Concat(PiezasPdf.EnvolverMarcado(ahora.Prepend(("Ahora:", Marca.Igual)), PapelPdf.AnchoUtil - anchoEtiqueta)).ToList();
        // La etiqueta queda al lado de las primeras líneas: no se separa de ellas.
        Asegurar(Math.Min(lineas.Count, Math.Max(2, etiquetas.Count)) * Estilos.Cuerpo.AltoLinea);
        for (var i = 0; i < lineas.Count; i++)
        {
            var linea = lineas[i];
            var nombre = i < etiquetas.Count ? etiquetas[i] : null;
            Bloque(Estilos.Cuerpo.AltoLinea, (lienzo, y) =>
            {
                if (nombre is not null)
                {
                    Estilos.Etiqueta.Dibujar(lienzo, nombre, PapelPdf.Margen, y + ((Estilos.Cuerpo.AltoLinea - Estilos.Etiqueta.AltoLinea) / 2));
                }

                PiezasPdf.DibujarMarcado(lienzo, linea, PapelPdf.Margen + anchoEtiqueta, y);
            });
        }

        Espacio(3);
    }

    /// <summary>Una línea horizontal de margen a margen: fina, o la gruesa y azul que cierra el encabezado de un documento.</summary>
    public void Regla(float espacioAntes = 6, float espacioDespues = 8, bool deMarca = false)
    {
        Espacio(espacioAntes);
        Bloque(espacioDespues, (lienzo, y) => Lineas.Horizontal(lienzo, y, PapelPdf.Margen, PapelPdf.Margen + PapelPdf.AnchoUtil,
            deMarca ? 1.5f : 0.5f, deMarca ? PapelPdf.AzulVitae : null));
    }

    /// <summary>Dibuja las páginas en el documento, cada una con su marco.</summary>
    public void Generar(SKDocument documento)
    {
        for (var i = 0; i < paginas.Count; i++)
        {
            var lienzo = documento.BeginPage(PapelPdf.Ancho, PapelPdf.Alto);
            foreach (var dibujar in paginas[i])
            {
                dibujar(lienzo);
            }

            marco?.Invoke(lienzo, i + 1, paginas.Count);
            documento.EndPage();
        }
    }

    /// <summary>Un PDF con las maquetas dadas, una tras otra (las copias de una orden, por ejemplo).</summary>
    public static byte[] Documento(SKDocumentPdfMetadata metadatos, IEnumerable<MaquetaPdf> maquetas)
    {
        using var salida = new MemoryStream();
        using (var documento = SKDocument.CreatePdf(salida, metadatos)
            ?? throw new InvalidOperationException("SkiaSharp no pudo crear el PDF."))
        {
            foreach (var maqueta in maquetas)
            {
                maqueta.Generar(documento);
            }

            documento.Close();
        }

        return salida.ToArray();
    }

    /// <summary>Metadatos comunes: título, asunto y Vitae Tech como autor. Nunca nombres de personas.</summary>
    public static SKDocumentPdfMetadata Metadatos(string titulo, string asunto, DateTimeOffset ahora) => new()
    {
        Title = titulo,
        Subject = asunto,
        Author = "Vitae Tech",
        Creator = "Vitae Tech",
        Producer = "Vitae Tech",
        Creation = ahora.UtcDateTime,
        Modified = ahora.UtcDateTime,
        RasterDpi = SKDocumentPdfMetadata.DefaultRasterDpi,
        EncodingQuality = SKDocumentPdfMetadata.DefaultEncodingQuality,
    };
}

/// <summary>Trazos comunes: reglas y los sellos de la orden.</summary>
internal static class Lineas
{
    public static void Horizontal(SKCanvas lienzo, float y, float desde, float hasta, float grosor = 0.5f, SKColor? color = null)
    {
        using var pintura = new SKPaint { Color = color ?? PapelPdf.TintaSecundaria, StrokeWidth = grosor, IsStroke = true, IsAntialias = true };
        lienzo.DrawLine(desde, y, hasta, y, pintura);
    }

    /// <summary>
    /// Sello en tinta azul, con el mismo estado que muestra la app: EN CURSO lleva borde simple; ENTREGADO, doble. Va derecho, sin girar: girado, un lector de
    /// pantalla o quien copie el texto lo recibiría letra por letra. <paramref name="derecha"/> y
    /// <paramref name="arriba"/> ubican su esquina superior derecha.
    /// </summary>
    public static void Sello(SKCanvas lienzo, bool entregado, float derecha, float arriba, float tamano)
    {
        var texto = TextoSello(entregado);
        var estilo = new Estilo(PapelPdf.SansSeminegrita, tamano, PapelPdf.AzulVitae, 1.2f);
        var relleno = tamano * 0.7f;
        var ancho = estilo.Medir(texto) + (2 * relleno);
        var alto = estilo.AltoLinea + relleno;
        var caja = new SKRect(derecha - ancho, arriba, derecha, arriba + alto);

        using var borde = new SKPaint { Color = PapelPdf.AzulVitae, IsStroke = true, StrokeWidth = tamano / 8, IsAntialias = true };
        lienzo.DrawRoundRect(caja, 2, 2, borde);
        if (entregado)
        {
            var separacion = tamano / 4;
            lienzo.DrawRoundRect(SKRect.Inflate(caja, -separacion, -separacion), 1.5f, 1.5f, borde);
        }

        estilo.Dibujar(lienzo, texto, caja.MidX, caja.Top + (relleno / 2), SKTextAlign.Center);
    }

    private static string TextoSello(bool entregado) => entregado ? "ENTREGADO" : "EN CURSO";

    /// <summary>Ancho y alto de un sello, para reservarle espacio.</summary>
    public static SKSize MedidaSello(bool entregado, float tamano)
    {
        var estilo = new Estilo(PapelPdf.SansSeminegrita, tamano, PapelPdf.AzulVitae, 1.2f);
        var relleno = tamano * 0.7f;
        return new SKSize(estilo.Medir(TextoSello(entregado)) + (2 * relleno), estilo.AltoLinea + relleno);
    }
}
