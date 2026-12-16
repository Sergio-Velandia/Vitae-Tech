using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>Ayudas HTTP: iniciar sesión y leer JSON con las mismas reglas que la API.</summary>
public static class Http
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    public static async Task<HttpResponseMessage> LoginAsync(this ApiFixture api, string correo, string contrasena) =>
        await api.ClienteAnonimo().PostAsJsonAsync("/api/auth/login", new { correo, contrasena }, Json);

    public static async Task<RespuestaTokens> IniciarSesionAsync(this ApiFixture api, Usuario usuario)
    {
        var respuesta = await api.LoginAsync(usuario.Correo, DatosDePrueba.Contrasena);
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<RespuestaTokens>(Json))!;
    }

    /// <summary>Cliente HTTP con sesión iniciada como <paramref name="usuario"/>.</summary>
    public static async Task<HttpClient> ClienteComoAsync(this ApiFixture api, Usuario usuario)
    {
        var tokens = await api.IniciarSesionAsync(usuario);
        return api.ClienteConToken(tokens.TokenAcceso);
    }

    public static HttpClient ClienteConToken(this ApiFixture api, string token)
    {
        var cliente = api.ClienteAnonimo();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    public static async Task<T> LeerAsync<T>(this HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.IsSuccessStatusCode, $"Se esperaba éxito y llegó {(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return (await respuesta.Content.ReadFromJsonAsync<T>(Json))!;
    }

    /// <summary>Los elementos de una respuesta paginada.</summary>
    public static async Task<IReadOnlyList<T>> LeerElementosAsync<T>(this HttpResponseMessage respuesta) =>
        (await respuesta.LeerAsync<ListaPaginada<T>>()).Elementos;
}
