using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Límite de intentos en login, renovación de sesión y aceptar invitación. Cada prueba arranca su propia API con un
/// límite bajo (3 por minuto) sobre la misma base, para no compartir cupos con las demás pruebas.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public sealed class LimiteIntentosTests(ApiFixture api)
{
    private const int Limite = 3;

    public static TheoryData<string, object> Rutas => new()
    {
        { "/api/auth/login", new { correo = "nadie@pruebas.test", contrasena = "no-es-la-contrasena" } },
        { "/api/auth/refresh", new { refreshToken = "token-que-no-existe" } },
        { "/api/invitaciones/aceptar", new { token = "token-que-no-existe", contrasena = "una-clave-larga-de-prueba" } },
    };

    [Theory]
    [MemberData(nameof(Rutas))]
    public async Task Pasado_el_limite_responde_429_con_retry_after(string ruta, object cuerpo)
    {
        await using var fabrica = FabricaConLimite();
        var http = fabrica.CreateClient();

        for (var i = 0; i < Limite; i++)
        {
            Assert.NotEqual(HttpStatusCode.TooManyRequests, (await http.PostAsJsonAsync(ruta, cuerpo, Http.Json)).StatusCode);
        }

        var bloqueada = await http.PostAsJsonAsync(ruta, cuerpo, Http.Json);

        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);
        var espera = bloqueada.Headers.RetryAfter?.Delta;
        Assert.NotNull(espera);
        Assert.InRange(espera.Value.TotalSeconds, 1, 60);
        Assert.Equal("application/problem+json", bloqueada.Content.Headers.ContentType?.MediaType);
        var problema = await bloqueada.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Demasiados intentos", problema.GetProperty("title").GetString());
        Assert.Contains($"Espera {(int)espera.Value.TotalSeconds} segundos", problema.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Bloqueado_el_login_ni_la_contrasena_correcta_pasa_pero_las_otras_rutas_si()
    {
        var cliente = await api.Datos.CrearUsuarioAsync();
        await using var fabrica = FabricaConLimite();
        var http = fabrica.CreateClient();

        for (var i = 0; i < Limite; i++)
        {
            await http.PostAsJsonAsync("/api/auth/login", new { correo = cliente.Correo, contrasena = "no-es-la-contrasena" }, Http.Json);
        }

        var correcta = await http.PostAsJsonAsync("/api/auth/login",
            new { correo = cliente.Correo, contrasena = DatosDePrueba.Contrasena }, Http.Json);
        var renovar = await http.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "token-que-no-existe" }, Http.Json);

        Assert.Equal(HttpStatusCode.TooManyRequests, correcta.StatusCode);
        // Cada ruta tiene su propio cupo.
        Assert.Equal(HttpStatusCode.Unauthorized, renovar.StatusCode);
    }

    [Fact]
    public async Task Cada_ip_tiene_su_propio_cupo()
    {
        await using var fabrica = FabricaConLimite();
        var server = fabrica.Server;

        for (var i = 0; i < Limite; i++)
        {
            Assert.Equal(StatusCodes.Status401Unauthorized, await LoginDesdeAsync(server, "203.0.113.7"));
        }

        Assert.Equal(StatusCodes.Status429TooManyRequests, await LoginDesdeAsync(server, "203.0.113.7"));
        Assert.Equal(StatusCodes.Status401Unauthorized, await LoginDesdeAsync(server, "198.51.100.20"));
    }

    private WebApplicationFactory<Program> FabricaConLimite() =>
        api.Fabrica.WithWebHostBuilder(web =>
        {
            web.UseSetting("LimiteIntentos:PermisosPorVentana", Limite.ToString(System.Globalization.CultureInfo.InvariantCulture));
            web.UseSetting("LimiteIntentos:VentanaSegundos", "60");
        });

    private static async Task<int> LoginDesdeAsync(TestServer server, string ip)
    {
        var contexto = await server.SendAsync(http =>
        {
            var cuerpo = JsonSerializer.SerializeToUtf8Bytes(new { correo = "nadie@pruebas.test", contrasena = "no-es-la-contrasena" });
            http.Request.Method = HttpMethods.Post;
            http.Request.Path = "/api/auth/login";
            http.Request.ContentType = "application/json";
            http.Request.ContentLength = cuerpo.Length;
            http.Request.Body = new MemoryStream(cuerpo);
            http.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        });
        return contexto.Response.StatusCode;
    }
}
