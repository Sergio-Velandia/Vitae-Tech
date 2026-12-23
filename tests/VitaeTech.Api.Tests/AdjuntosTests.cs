using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>Evidencias y foto de la ficha por HTTP: subida, límites, cabeceras de descarga y aislamiento.</summary>
[Collection(ColeccionApi.Nombre)]
public class AdjuntosTests(ApiFixture api)
{
    [Fact]
    public async Task El_admin_sube_una_foto_y_el_cliente_la_descarga_sin_metadatos()
    {
        var (cliente, servicio) = await ServicioDeClienteAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias",
            Formulario("foto", Imagenes.JpegConExif(80, 40, orientacion: 6), "Ventilador lleno de polvo."));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var evidencia = await respuesta.LeerAsync<EvidenciaDto>();
        Assert.Equal((TipoEvidencia.Foto, "Ventilador lleno de polvo.", Adjunto.Jpeg), (evidencia.Tipo, evidencia.Descripcion, evidencia.TipoContenido));
        Assert.Equal($"/api/evidencias/{evidencia.Id}/contenido", respuesta.Headers.Location?.AbsolutePath);

        var deCliente = await (await api.ClienteComoAsync(cliente)).GetAsync($"/api/evidencias/{evidencia.Id}/contenido");
        Assert.Equal(HttpStatusCode.OK, deCliente.StatusCode);
        Assert.Equal("image/jpeg", deCliente.Content.Headers.ContentType?.MediaType);
        AssertCabecerasSeguras(deCliente);
        Assert.Equal("inline", deCliente.Content.Headers.ContentDisposition?.DispositionType);
        var bytes = await deCliente.Content.ReadAsByteArrayAsync();
        Assert.Equal(evidencia.Tamano, bytes.Length);
        Assert.DoesNotContain(Imagenes.CentinelaExif, Encoding.ASCII.GetString(bytes));
        using var imagen = SKBitmap.Decode(bytes);
        Assert.Equal((40, 80), (imagen.Width, imagen.Height));

        // El servicio lista la evidencia, sin su contenido.
        var detalle = await (await api.ClienteComoAsync(cliente)).GetAsync($"/api/servicios/{servicio.Id}");
        Assert.Equal(evidencia, Assert.Single((await detalle.LeerAsync<ServicioDto>()).Evidencias));
    }

    [Fact]
    public async Task El_pdf_y_el_texto_vuelven_igual_y_como_descarga_con_el_nombre_de_la_api()
    {
        var (cliente, servicio) = await ServicioDeClienteAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var pdf = Encoding.ASCII.GetBytes("%PDF-1.4\n% informe de la herramienta\n%%EOF\n");
        var texto = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("SMART: sin errores. Temperatura 38 °C.\n", 300)));
        var http = await api.ClienteComoAsync(cliente);

        foreach (var (contenido, tipo, extension) in new[] { (pdf, "application/pdf", "pdf"), (texto, "text/plain", "txt") })
        {
            var evidencia = await (await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias",
                Formulario("resultado_herramienta", contenido, nombre: "../../informe.html"))).LeerAsync<EvidenciaDto>();
            var descarga = await http.GetAsync($"/api/evidencias/{evidencia.Id}/contenido");

            Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
            Assert.Equal(contenido, await descarga.Content.ReadAsByteArrayAsync());
            Assert.Equal((tipo, contenido.Length), (evidencia.TipoContenido, evidencia.Tamano));
            Assert.Equal(tipo, descarga.Content.Headers.ContentType?.MediaType);
            AssertCabecerasSeguras(descarga);
            Assert.Equal("attachment", descarga.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal($"evidencia-{evidencia.Id}.{extension}", descarga.Content.Headers.ContentDisposition?.FileNameStar);
        }

        // El texto se guarda comprimido.
        await using var db = api.Datos.NuevoContexto();
        var guardado = await db.Adjuntos.IgnoreQueryFilters().Where(a => a.TipoContenido == Adjunto.Texto && a.TamanoOriginal == texto.Length)
            .OrderByDescending(a => a.CreadoEn).FirstAsync(TestContext.Current.CancellationToken);
        Assert.Equal(Adjunto.Brotli, guardado.Codificacion);
        Assert.True(guardado.TamanoGuardado < texto.Length / 10);
    }

    [Theory]
    [InlineData("foto", "<!DOCTYPE html><html><body><script>alert(1)</script></body></html>")]
    [InlineData("resultado_herramienta", "<svg xmlns=\"http://www.w3.org/2000/svg\" onload=\"alert(1)\"/>")]
    public async Task Un_html_o_un_svg_disfrazado_es_un_415(string tipo, string contenido)
    {
        var (_, servicio) = await ServicioDeClienteAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias",
            Formulario(tipo, Encoding.UTF8.GetBytes(contenido), nombre: "foto.jpg", tipoContenido: "image/jpeg"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, respuesta.StatusCode);
        Assert.Equal("Tipo de archivo no admitido", (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json))!.Title);
    }

    [Fact]
    public async Task Un_archivo_de_mas_de_10_mb_es_un_413()
    {
        var (_, servicio) = await ServicioDeClienteAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var grande = Encoding.ASCII.GetBytes("%PDF-1.4\n").Concat(new byte[10 * 1024 * 1024]).ToArray();

        var respuesta = await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias", Formulario("resultado_herramienta", grande));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, respuesta.StatusCode);
        Assert.Equal("Archivo demasiado grande", (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json))!.Title);
    }

    [Fact]
    public async Task Una_imagen_de_demasiados_megapixeles_es_un_413()
    {
        var (_, servicio) = await ServicioDeClienteAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias",
            Formulario("captura", Imagenes.PngSoloCabecera(10_000, 5_000)));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, respuesta.StatusCode);
    }

    [Fact]
    public async Task Los_datos_del_formulario_se_validan()
    {
        var (_, servicio) = await ServicioDeClienteAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var sinArchivo = new MultipartFormDataContent { { new StringContent("foto"), "tipo" } };

        var tipoMalo = await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias", Formulario("video", [1, 2, 3]));
        var faltaArchivo = await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias", sinArchivo);
        var conSecreto = await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias",
            Formulario("resultado_herramienta", "ok"u8.ToArray(), "Clave de Windows: ABCDE-FGHIJ-KLMNO-PQRST-UVWXY"));

        Assert.Equal(HttpStatusCode.BadRequest, tipoMalo.StatusCode);
        Assert.Contains("tipo", (await tipoMalo.Content.ReadFromJsonAsync<ValidationProblemDetails>(Http.Json))!.Errors.Keys);
        Assert.Equal(HttpStatusCode.BadRequest, faltaArchivo.StatusCode);
        Assert.Contains("archivo", (await faltaArchivo.Content.ReadFromJsonAsync<ValidationProblemDetails>(Http.Json))!.Errors.Keys);
        Assert.Equal(HttpStatusCode.BadRequest, conSecreto.StatusCode);
        Assert.Contains("descripcion", (await conSecreto.Content.ReadFromJsonAsync<ValidationProblemDetails>(Http.Json))!.Errors.Keys);
    }

    [Fact]
    public async Task Un_servicio_admite_hasta_20_evidencias()
    {
        var (_, servicio) = await ServicioDeClienteAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        for (var i = 0; i < 20; i++)
        {
            var subida = await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias",
                Formulario("resultado_herramienta", Encoding.UTF8.GetBytes($"Prueba {i}")));
            Assert.Equal(HttpStatusCode.Created, subida.StatusCode);
        }

        var otra = await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias", Formulario("resultado_herramienta", "Una más"u8.ToArray()));

        Assert.Equal(HttpStatusCode.Conflict, otra.StatusCode);
        Assert.Equal("Máximo de evidencias", (await otra.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json))!.Title);
    }

    [Fact]
    public async Task La_evidencia_y_la_foto_de_otra_empresa_responden_igual_que_las_inexistentes()
    {
        var (_, servicio) = await ServicioDeClienteAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var evidencia = await (await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias",
            Formulario("resultado_herramienta", "Informe"u8.ToArray()))).LeerAsync<EvidenciaDto>();
        (await admin.PostAsync($"/api/equipos/{servicio.EquipoId}/foto", Foto())).EnsureSuccessStatusCode();
        var (otro, _) = await ServicioDeClienteAsync();
        var http = await api.ClienteComoAsync(otro);

        foreach (var (ajena, inexistente) in new[]
        {
            ($"/api/evidencias/{evidencia.Id}/contenido", $"/api/evidencias/{Guid.NewGuid()}/contenido"),
            ($"/api/equipos/{servicio.EquipoId}/foto", $"/api/equipos/{Guid.NewGuid()}/foto"),
        })
        {
            var deAjena = await http.GetAsync(ajena);
            var deInexistente = await http.GetAsync(inexistente);

            Assert.Equal(HttpStatusCode.NotFound, deAjena.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, deInexistente.StatusCode);
            Assert.Equal(await Cuerpo(deInexistente), await Cuerpo(deAjena));
        }

        // El admin ve las dos.
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/evidencias/{evidencia.Id}/contenido")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/equipos/{servicio.EquipoId}/foto")).StatusCode);
    }

    [Fact]
    public async Task La_foto_de_la_ficha_queda_como_correccion_y_conserva_la_anterior()
    {
        var (cliente, servicio) = await ServicioDeClienteAsync();
        var equipoId = servicio.EquipoId;
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var http = await api.ClienteComoAsync(cliente);
        Assert.False((await (await http.GetAsync($"/api/equipos/{equipoId}")).LeerAsync<EquipoDto>()).TieneFoto);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/equipos/{equipoId}/foto")).StatusCode);

        var primera = await admin.PostAsync($"/api/equipos/{equipoId}/foto", Foto());
        var segunda = await admin.PostAsync($"/api/equipos/{equipoId}/foto", Foto(motivo: "La primera no mostraba la etiqueta."));

        Assert.Equal(HttpStatusCode.Created, primera.StatusCode);
        Assert.Equal($"/api/equipos/{equipoId}/foto", primera.Headers.Location?.AbsolutePath);
        var correcciones = new[] { await primera.LeerAsync<EventoHistorialDto>(), await segunda.LeerAsync<EventoHistorialDto>() };
        Assert.Equal(["Se agregó la foto del equipo.", "La primera no mostraba la etiqueta."], correcciones.Select(c => c.Correccion!.Motivo));
        Assert.Equal(ObjetivoCorreccion.Equipo, correcciones[0].Correccion!.Objetivo);
        var fotoAnterior = correcciones[1].Correccion!.VersionAnterior.GetProperty("ficha").GetProperty("fotoAdjuntoId").GetGuid();
        Assert.Equal(fotoAnterior, correcciones[0].Correccion!.VersionNueva.GetProperty("ficha").GetProperty("fotoAdjuntoId").GetGuid());

        Assert.True((await (await http.GetAsync($"/api/equipos/{equipoId}")).LeerAsync<EquipoDto>()).TieneFoto);
        // En el PDF, poner la foto no se llama corrección: no arregla ningún error.
        var pdf = Pdf.Texto(await http.GetByteArrayAsync($"/api/equipos/{equipoId}/historial.pdf"));
        Assert.Contains("Foto agregada", pdf, StringComparison.Ordinal);
        Assert.Contains("Foto cambiada", pdf, StringComparison.Ordinal);
        Assert.Contains("La primera no mostraba la etiqueta.", pdf, StringComparison.Ordinal);
        Assert.DoesNotContain("Corrige los datos del equipo", pdf, StringComparison.Ordinal);
        Assert.DoesNotContain("Lo registró el técnico", pdf, StringComparison.Ordinal);

        var descarga = await http.GetAsync($"/api/equipos/{equipoId}/foto");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        Assert.Equal("image/jpeg", descarga.Content.Headers.ContentType?.MediaType);
        AssertCabecerasSeguras(descarga);
        var vigente = correcciones[1].Correccion!.VersionNueva.GetProperty("ficha").GetProperty("fotoAdjuntoId").GetGuid();
        await using var db = api.Datos.NuevoContexto();
        var guardada = await db.Adjuntos.IgnoreQueryFilters().SingleAsync(a => a.Id == vigente, TestContext.Current.CancellationToken);
        Assert.Equal(guardada.Contenido, await descarga.Content.ReadAsByteArrayAsync());
        Assert.True(await db.Adjuntos.IgnoreQueryFilters().AnyAsync(a => a.Id == fotoAnterior, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task La_foto_no_se_agrega_a_un_equipo_pendiente_ni_sin_ficha()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var pendiente = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.Pendiente);
        var sinFicha = await api.Datos.CrearEquipoAsync(empresa, conFicha: false);
        var activo = await api.Datos.CrearEquipoAsync(empresa);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/equipos/{pendiente.Id}/foto", Foto())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/equipos/{sinFicha.Id}/foto", Foto())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/api/equipos/{Guid.NewGuid()}/foto", Foto())).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType,
            (await admin.PostAsync($"/api/equipos/{activo.Id}/foto", Foto(contenido: "%PDF-1.4"u8.ToArray()))).StatusCode);
    }

    /// <summary>Un cliente con un equipo de su empresa que tiene un servicio abierto.</summary>
    private async Task<(Usuario Cliente, EventoServicio Servicio)> ServicioDeClienteAsync()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        return (cliente, await api.Datos.CrearServicioAsync(equipo));
    }

    public static MultipartFormDataContent Formulario(string tipo, byte[] contenido, string? descripcion = null, string nombre = "archivo.bin",
        string tipoContenido = "application/octet-stream")
    {
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new MediaTypeHeaderValue(tipoContenido);
        var formulario = new MultipartFormDataContent { { new StringContent(tipo), "tipo" }, { archivo, "archivo", nombre } };
        if (descripcion is not null)
        {
            formulario.Add(new StringContent(descripcion), "descripcion");
        }

        return formulario;
    }

    public static MultipartFormDataContent Foto(byte[]? contenido = null, string? motivo = null)
    {
        var archivo = new ByteArrayContent(contenido ?? Imagenes.DosColores(120, 90, SKEncodedImageFormat.Jpeg));
        var formulario = new MultipartFormDataContent { { archivo, "archivo", "foto.jpg" } };
        if (motivo is not null)
        {
            formulario.Add(new StringContent(motivo), "motivo");
        }

        return formulario;
    }

    private static void AssertCabecerasSeguras(HttpResponseMessage respuesta)
    {
        Assert.Equal("nosniff", Assert.Single(respuesta.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("default-src 'none'; sandbox", Assert.Single(respuesta.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal((true, true, false), (respuesta.Headers.CacheControl!.Private, respuesta.Headers.CacheControl.NoStore,
            respuesta.Headers.CacheControl.Public));
    }

    /// <summary>El cuerpo sin el traceId, que cambia en cada petición.</summary>
    private static async Task<string> Cuerpo(HttpResponseMessage respuesta)
    {
        var problema = (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json))!;
        return $"{problema.Status}|{problema.Title}|{problema.Detail}|{problema.Type}";
    }
}
