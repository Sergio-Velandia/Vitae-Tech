using System.Net;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>CORS: solo el origen de App:UrlFrontend llama a la API desde el navegador, con la cookie de sesión.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class CorsTests(ApiFixture api)
{
    // El fixture configura App:UrlFrontend con barra final; el origen no la lleva.
    private const string Frontend = ApiFixture.UrlFrontend;

    [Fact]
    public async Task El_frontend_pasa_la_comprobacion_previa_con_credenciales()
    {
        var respuesta = await ComprobacionAsync(Frontend, "POST", "content-type,authorization");

        Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
        Assert.Equal(Frontend, Unica(respuesta, "Access-Control-Allow-Origin"));
        Assert.Equal("true", Unica(respuesta, "Access-Control-Allow-Credentials"));
        Assert.Contains("POST", Unica(respuesta, "Access-Control-Allow-Methods"));
    }

    [Theory]
    [InlineData("https://otro-sitio.test")]
    [InlineData("http://app.vitae.test")]
    [InlineData("https://app.vitae.test.otro-sitio.test")]
    public async Task Otro_origen_no_recibe_permiso(string origen)
    {
        var comprobacion = await ComprobacionAsync(origen, "POST", "content-type");
        var lectura = await LeerConOrigenAsync(origen);

        Assert.False(comprobacion.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.False(lectura.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Una_respuesta_al_frontend_deja_leer_las_cabeceras_que_necesita()
    {
        var respuesta = await LeerConOrigenAsync(Frontend);

        Assert.Equal(Frontend, Unica(respuesta, "Access-Control-Allow-Origin"));
        Assert.Equal(["Content-Disposition", "Location", "Retry-After"],
            Unica(respuesta, "Access-Control-Expose-Headers").Split(',', StringSplitOptions.TrimEntries));
    }

    private Task<HttpResponseMessage> ComprobacionAsync(string origen, string metodo, string cabeceras)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Options, "/api/auth/refresh");
        peticion.Headers.Add("Origin", origen);
        peticion.Headers.Add("Access-Control-Request-Method", metodo);
        peticion.Headers.Add("Access-Control-Request-Headers", cabeceras);
        return api.ClienteAnonimo().SendAsync(peticion);
    }

    private Task<HttpResponseMessage> LeerConOrigenAsync(string origen)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        peticion.Headers.Add("Origin", origen);
        return api.ClienteAnonimo().SendAsync(peticion);
    }

    private static string Unica(HttpResponseMessage respuesta, string cabecera) =>
        Assert.Single(respuesta.Headers.GetValues(cabecera));
}
