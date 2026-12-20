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

    public static async Task<SesionDePrueba> IniciarSesionAsync(this ApiFixture api, Usuario usuario)
    {
        var respuesta = await api.LoginAsync(usuario.Correo, DatosDePrueba.Contrasena);
        respuesta.EnsureSuccessStatusCode();
        var tokens = (await respuesta.Content.ReadFromJsonAsync<RespuestaTokens>(Json))!;
        return new SesionDePrueba(tokens.TokenAcceso, RefreshDe(respuesta), tokens);
    }

    /// <summary>
    /// La cookie <c>vitae_sesion</c> que dejó una respuesta, leída del <c>Set-Cookie</c> tal como llega. Las pruebas la
    /// reenvían a mano: el servidor de pruebas habla http y un cliente con cookies no enviaría una cookie Secure.
    /// </summary>
    public static CookieRecibida? CookieDeSesion(HttpResponseMessage respuesta)
    {
        if (!respuesta.Headers.TryGetValues("Set-Cookie", out var cabeceras))
        {
            return null;
        }

        var linea = cabeceras.SingleOrDefault(c => c.StartsWith(CookieSesion.Nombre + "=", StringComparison.Ordinal));
        if (linea is null)
        {
            return null;
        }

        var partes = linea.Split(';', StringSplitOptions.TrimEntries);
        var atributos = partes.Skip(1).ToDictionary(
            p => p.Split('=', 2)[0].ToLowerInvariant(), p => p.Contains('=') ? p.Split('=', 2)[1] : string.Empty);
        return new CookieRecibida(partes[0][(CookieSesion.Nombre.Length + 1)..], atributos);
    }

    /// <summary>El refresh token que dejó una respuesta en su cookie.</summary>
    public static string RefreshDe(HttpResponseMessage respuesta) =>
        CookieDeSesion(respuesta)?.Valor ?? throw new InvalidOperationException("La respuesta no dejó la cookie de sesión.");

    /// <summary>POST a <paramref name="ruta"/> con la cookie de sesión (si hay) y sin cuerpo, como lo hace el navegador.</summary>
    public static Task<HttpResponseMessage> PostConCookieAsync(this ApiFixture api, string ruta, string? refreshToken)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, ruta);
        if (refreshToken is not null)
        {
            peticion.Headers.Add("Cookie", $"{CookieSesion.Nombre}={refreshToken}");
        }

        return api.ClienteAnonimo().SendAsync(peticion);
    }

    public static Task<HttpResponseMessage> RenovarAsync(this ApiFixture api, string? refreshToken) =>
        api.PostConCookieAsync("/api/auth/refresh", refreshToken);

    public static Task<HttpResponseMessage> CerrarSesionAsync(this ApiFixture api, string? refreshToken) =>
        api.PostConCookieAsync("/api/auth/logout", refreshToken);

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

/// <summary>Una sesión de prueba: el token de acceso del cuerpo y el refresh token de la cookie.</summary>
public sealed record SesionDePrueba(string TokenAcceso, string RefreshToken, RespuestaTokens Respuesta);

/// <summary>Una cookie de una respuesta: su valor y sus atributos en minúscula (path, expires, secure, httponly, samesite).</summary>
public sealed record CookieRecibida(string Valor, IReadOnlyDictionary<string, string> Atributos);
