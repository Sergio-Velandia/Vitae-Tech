using System.Net;
using System.Text.Json;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>Swagger documenta la API como se promete en el README.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class DocumentacionTests(ApiFixture api)
{
    [Fact]
    public async Task Swagger_agrupa_por_componente_y_ofrece_jwt()
    {
        var respuesta = await api.ClienteAnonimo().GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        using var doc = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        var raiz = doc.RootElement;

        // El encabezado nombra la fase vigente sobre las ocho del proyecto (el MVP son las fases 1 a 6).
        var descripcion = raiz.GetProperty("info").GetProperty("description").GetString()!;
        Assert.Matches(@"\*\*Fase [1-8] de 8:\*\*", descripcion);
        Assert.Contains("**Fase 4 de 8:**", descripcion);

        var grupos = raiz.GetProperty("tags").EnumerateArray().Select(t => t.GetProperty("name").GetString()).ToList();
        Assert.Equal(["Autenticación", "Empresas y usuarios", "Inventario", "Historial", "Informes", "Privacidad", "Parte interna"], grupos);

        var bearer = raiz.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());

        var rutas = raiz.GetProperty("paths");
        // Login no lleva candado; listar equipos sí.
        Assert.False(rutas.GetProperty("/api/auth/login").GetProperty("post").TryGetProperty("security", out _));
        Assert.True(rutas.GetProperty("/api/equipos").GetProperty("get").TryGetProperty("security", out _));

        // Los informes piden sesión y se documentan como PDF.
        var historialPdf = rutas.GetProperty("/api/equipos/{id}/historial.pdf").GetProperty("get");
        Assert.True(historialPdf.TryGetProperty("security", out _));
        Assert.True(historialPdf.GetProperty("responses").GetProperty("200").GetProperty("content").TryGetProperty("application/pdf", out _));

        // Los enums se documentan con los mismos valores que la base de datos.
        var estados = raiz.GetProperty("components").GetProperty("schemas").GetProperty("EstadoEquipo")
            .GetProperty("enum").EnumerateArray().Select(e => e.GetString());
        Assert.Equal(["pendiente", "activo", "de_baja", "rechazado"], estados);

        // Los formularios de subida usan los mismos nombres en camelCase que el JSON, y el archivo va como binario.
        var formulario = rutas.GetProperty("/api/servicios/{id}/evidencias").GetProperty("post").GetProperty("requestBody")
            .GetProperty("content").GetProperty("multipart/form-data").GetProperty("schema");
        Assert.Equal(["tipo", "descripcion", "archivo"], formulario.GetProperty("properties").EnumerateObject().Select(p => p.Name));
        Assert.Equal("binary", formulario.GetProperty("properties").GetProperty("archivo").GetProperty("format").GetString());
        var descarga = rutas.GetProperty("/api/evidencias/{id}/contenido").GetProperty("get").GetProperty("responses").GetProperty("200")
            .GetProperty("content");
        Assert.Equal(["image/jpeg", "image/png", "application/pdf", "text/plain"], descarga.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task La_interfaz_de_swagger_carga_con_su_hoja_de_estilos()
    {
        Assert.Equal(HttpStatusCode.OK, (await api.ClienteAnonimo().GetAsync("/swagger/index.html")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.ClienteAnonimo().GetAsync("/swagger-ui/vitae.css")).StatusCode);
    }
}
