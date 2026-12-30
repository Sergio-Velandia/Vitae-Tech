using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace VitaeTech.Api.Tests;

/// <summary>Etiqueta de activo en SVG: el QR lleva a la página del equipo y la etiqueta no muestra datos internos.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed partial class EtiquetaTests(ApiFixture api)
{
    private static readonly XNamespace _svg = "http://www.w3.org/2000/svg";

    [Fact]
    public async Task El_qr_se_decodifica_con_la_url_del_equipo()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.GetAsync($"/api/equipos/{equipo.Id}/etiqueta");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("image/svg+xml", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Contains("default-src 'none'", respuesta.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        var svg = XDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        Assert.Equal($"{ApiFixture.UrlFrontend}/equipos/{equipo.CodigoQr}", DecodificarQr(svg));
        Assert.Equal(equipo.CodigoQr, Texto(svg, "codigo"));
        Assert.Equal($"Serial {equipo.Serial}", Texto(svg, "identificacion"));
    }

    /// <summary>
    /// Dos códigos cuyo QR ZXing no encuentra si lo busca como en una foto. El dibujo está bien: con la lectura exacta se leen siempre.
    /// Con códigos al azar, este caso salía una de cada 200 veces.
    /// </summary>
    [Theory]
    [InlineData("VT-SU57466E")]
    [InlineData("QR-01F713D47ED4")]
    public void Un_qr_dificil_de_encontrar_tambien_se_lee(string codigo)
    {
        var svg = XDocument.Parse(EtiquetaActivo.Generar(ApiFixture.UrlFrontend, codigo, "SN-FICTICIO", null));

        Assert.Equal($"{ApiFixture.UrlFrontend}/equipos/{codigo}", DecodificarQr(svg));
    }

    [Fact]
    public async Task La_etiqueta_no_lleva_datos_internos_del_equipo_ni_del_cliente()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ficha = Cuerpos.Ficha();
        string[] camposFicha = ["procesador", "sistemaOperativo", "versionSo", "usoPrincipal", "asignadoA", "placaBase", "grafica",
            "fuente", "red", "perifericos", "softwarePrincipal", "antivirus", "ubicacion", "horarioUso"];
        foreach (var campo in camposFicha)
        {
            ficha = ficha.Con(campo, $"interno-{campo}");
        }

        var cuerpo = Cuerpos.Equipo(empresa.Id).Con("marca", "interno-marca").Con("modelo", "interno-modelo").Con("ficha", ficha);
        var equipo = await (await admin.PostAsJsonAsync("/api/equipos", cuerpo, Http.Json)).LeerAsync<EquipoDto>();

        var texto = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/etiqueta")).Content.ReadAsStringAsync();
        var svg = XDocument.Parse(texto);

        // Sin la fuente incrustada (base64 al azar), ningún dato interno aparece en ninguna parte del SVG.
        svg.Descendants(_svg + "style").Remove();
        var sinFuente = svg.ToString();
        Assert.DoesNotContain("interno-", sinFuente, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(empresa.Nombre, sinFuente, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(empresa.Contacto, sinFuente, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("precio", sinFuente, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("nota", sinFuente, StringComparison.OrdinalIgnoreCase);

        // Los únicos textos son el título accesible, el código VT y el serial; el QR solo lleva la URL.
        var textos = svg.Descendants().Where(e => !e.HasElements && !string.IsNullOrEmpty(e.Value)).Select(e => e.Value).ToList();
        Assert.Equal(
            [$"Etiqueta de activo de Vitae Tech. Código {equipo.CodigoQr}. Serial {equipo.Serial}.", equipo.CodigoQr, $"Serial {equipo.Serial}"],
            textos);
        Assert.Equal($"{ApiFixture.UrlFrontend}/equipos/{equipo.CodigoQr}", DecodificarQr(XDocument.Parse(texto)));
    }

    [Fact]
    public async Task Sin_serial_muestra_el_codigo_interno()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var cuerpo = Cuerpos.Equipo(empresa.Id).Con("serial", null).Con("codigoInterno", "RECEP-01");
        var equipo = await (await admin.PostAsJsonAsync("/api/equipos", cuerpo, Http.Json)).LeerAsync<EquipoDto>();

        var svg = XDocument.Parse(await (await admin.GetAsync($"/api/equipos/{equipo.Id}/etiqueta")).Content.ReadAsStringAsync());

        Assert.Equal("Código interno RECEP-01", Texto(svg, "identificacion"));
    }

    [Fact]
    public async Task Un_serial_largo_o_con_simbolos_cabe_y_queda_escapado()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var largo = "SN<&>\"" + new string('X', 94);
        var equipo = await (await admin.PostAsJsonAsync("/api/equipos", Cuerpos.Equipo(empresa.Id).Con("serial", largo), Http.Json))
            .LeerAsync<EquipoDto>();

        var svg = XDocument.Parse(await (await admin.GetAsync($"/api/equipos/{equipo.Id}/etiqueta")).Content.ReadAsStringAsync());

        var linea = svg.Descendants(_svg + "text").Single(t => (string?)t.Attribute("id") == "identificacion");
        var tamano = double.Parse((string)linea.Attribute("font-size")!, CultureInfo.InvariantCulture);
        Assert.StartsWith("Serial SN<&>\"XX", linea.Value, StringComparison.Ordinal);
        Assert.EndsWith("…", linea.Value, StringComparison.Ordinal);
        Assert.InRange(tamano, 13, 21);
        // IBM Plex Mono: cada carácter mide 0,6 em; la columna mide 280 unidades.
        Assert.True(linea.Value.Length * 0.6 * tamano <= 280, $"{linea.Value.Length} caracteres a {tamano} no caben");
    }

    [Fact]
    public async Task La_etiqueta_y_el_codigo_respetan_el_acceso()
    {
        var propia = await api.Datos.CrearEmpresaAsync();
        var ajena = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, propia);
        var suyo = await api.Datos.CrearEquipoAsync(propia);
        var deOtro = await api.Datos.CrearEquipoAsync(ajena);
        var http = await api.ClienteComoAsync(cliente);
        var anonimo = api.ClienteAnonimo();

        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/equipos/{suyo.Id}/etiqueta")).StatusCode);
        var porCodigo = await (await http.GetAsync($"/api/equipos/codigo/{suyo.CodigoQr.ToLowerInvariant()}")).LeerAsync<EquipoDto>();
        Assert.Equal(suyo.Id, porCodigo.Id);

        // Ajeno: 404, igual que si no existiera. Sin sesión: 401 (el frontend manda al login).
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/equipos/{deOtro.Id}/etiqueta")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/equipos/codigo/{deOtro.CodigoQr}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/api/equipos/codigo/VT-NOEXISTE")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"/api/equipos/{suyo.Id}/etiqueta")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"/api/equipos/codigo/{suyo.CodigoQr}")).StatusCode);
    }

    [Theory]
    [InlineData(EstadoEquipo.Pendiente)]
    [InlineData(EstadoEquipo.DeBaja)]
    [InlineData(EstadoEquipo.Rechazado)]
    public async Task Solo_un_equipo_activo_tiene_etiqueta(EstadoEquipo estado)
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa, estado);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.GetAsync($"/api/equipos/{equipo.Id}/etiqueta");

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains("Solo se imprime la etiqueta de un equipo activo", await respuesta.Content.ReadAsStringAsync());
    }

    private static string Texto(XDocument svg, string id) =>
        svg.Descendants(_svg + "text").Single(t => (string?)t.Attribute("id") == id).Value;

    /// <summary>
    /// La imagen la pinta la propia prueba: recta y solo con el QR. Así se lee módulo por módulo, sin buscarlo como en una foto, que con
    /// algunos códigos no funciona.
    /// </summary>
    internal static readonly Dictionary<DecodeHintType, object> LecturaExacta = new() { [DecodeHintType.PURE_BARCODE] = true };

    /// <summary>
    /// Reconstruye la cuadrícula del QR desde el SVG (un tramo "M x y h n v1 h-n z" por fila), la pinta en píxeles
    /// grises en memoria y la decodifica con ZXing.
    /// </summary>
    internal static string DecodificarQr(XDocument svg)
    {
        var qr = svg.Descendants(_svg + "svg").Single(e => (string?)e.Attribute("id") == "qr");
        var lado = int.Parse(((string)qr.Attribute("viewBox")!).Split(' ')[2], CultureInfo.InvariantCulture);
        var d = (string)qr.Element(_svg + "path")!.Attribute("d")!;

        const int Escala = 4;
        var ancho = lado * Escala;
        var pixeles = Enumerable.Repeat((byte)255, ancho * ancho).ToArray();
        foreach (Match tramo in Tramo().Matches(d))
        {
            var x = int.Parse(tramo.Groups[1].Value, CultureInfo.InvariantCulture);
            var y = int.Parse(tramo.Groups[2].Value, CultureInfo.InvariantCulture);
            var largo = int.Parse(tramo.Groups[3].Value, CultureInfo.InvariantCulture);
            for (var py = y * Escala; py < (y + 1) * Escala; py++)
            {
                Array.Fill(pixeles, (byte)0, (py * ancho) + (x * Escala), largo * Escala);
            }
        }

        var fuente = new RGBLuminanceSource(pixeles, ancho, ancho, RGBLuminanceSource.BitmapFormat.Gray8);
        var resultado = new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(fuente)), LecturaExacta);
        Assert.NotNull(resultado);
        return resultado.Text;
    }

    [GeneratedRegex(@"M(\d+) (\d+)h(\d+)v1h-\d+z")]
    private static partial Regex Tramo();
}
