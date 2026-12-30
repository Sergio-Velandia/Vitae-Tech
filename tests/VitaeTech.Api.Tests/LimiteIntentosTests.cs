using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Límite de intentos. Cada prueba arranca su propia API, sobre la misma base, con los cupos por defecto de
/// appsettings.json (las demás pruebas los suben para no chocar con ellos). Cada petición declara su IP.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public sealed class LimiteIntentosTests(ApiFixture api)
{
    private const string Oficina = "203.0.113.7";
    private const string OtraOficina = "198.51.100.20";
    private const string ClaveIncorrecta = "no-es-la-contrasena";

    /// <summary>Varias personas de una oficina detrás de la misma IP pública (NAT).</summary>
    [Fact]
    public async Task Dos_correos_desde_la_misma_ip_no_se_bloquean_entre_si()
    {
        var laura = await api.Datos.CrearUsuarioAsync();
        var andres = await api.Datos.CrearUsuarioAsync();
        await using var fabrica = FabricaConCuposReales();

        // Laura se equivoca hasta agotar su cupo.
        for (var i = 0; i < 6; i++)
        {
            await LoginAsync(fabrica.Server, Oficina, laura.Correo, ClaveIncorrecta);
        }

        // Andrés, en el computador de al lado, entra sin problema.
        Assert.Equal(StatusCodes.Status200OK, (await LoginAsync(fabrica.Server, Oficina, andres.Correo, DatosDePrueba.Contrasena)).Estado);
    }

    [Fact]
    public async Task El_limite_por_correo_bloquea_el_sexto_intento()
    {
        var cliente = await api.Datos.CrearUsuarioAsync();
        await using var fabrica = FabricaConCuposReales();

        for (var i = 1; i <= 5; i++)
        {
            Assert.Equal(StatusCodes.Status401Unauthorized, (await LoginAsync(fabrica.Server, Oficina, cliente.Correo, ClaveIncorrecta)).Estado);
        }

        // Sexto intento: bloqueado, aunque esta vez la contraseña sea la correcta. El correo se compara normalizado.
        var sexto = await LoginAsync(fabrica.Server, Oficina, cliente.Correo.ToUpperInvariant(), DatosDePrueba.Contrasena);
        AssertBloqueado(sexto);

        // Desde otra IP, la misma cuenta tiene su propio cupo.
        Assert.Equal(StatusCodes.Status200OK, (await LoginAsync(fabrica.Server, OtraOficina, cliente.Correo, DatosDePrueba.Contrasena)).Estado);
    }

    [Fact]
    public async Task El_limite_por_ip_bloquea_a_quien_rota_correos()
    {
        await using var fabrica = FabricaConCuposReales();

        for (var i = 1; i <= 30; i++)
        {
            Assert.Equal(StatusCodes.Status401Unauthorized, (await LoginAsync(fabrica.Server, Oficina, $"prueba-{i}@pruebas.test", ClaveIncorrecta)).Estado);
        }

        AssertBloqueado(await LoginAsync(fabrica.Server, Oficina, "prueba-31@pruebas.test", ClaveIncorrecta));
        // Otra IP no está afectada.
        Assert.Equal(StatusCodes.Status401Unauthorized, (await LoginAsync(fabrica.Server, OtraOficina, "prueba-31@pruebas.test", ClaveIncorrecta)).Estado);
    }

    [Theory]
    [InlineData("/api/auth/refresh", 60)]
    [InlineData("/api/invitaciones/aceptar", 5)]
    public async Task Renovacion_e_invitacion_tienen_su_propio_limite_por_ip(string ruta, int cupo)
    {
        await using var fabrica = FabricaConCuposReales();
        // La renovación no lleva cuerpo: el refresh token llega en la cookie.
        var esRenovacion = ruta.EndsWith("refresh", StringComparison.Ordinal);
        object cuerpo = esRenovacion ? new { } : new { token = "token-que-no-existe", contrasena = "una-clave-larga-de-prueba" };
        var cookie = esRenovacion ? "token-que-no-existe" : null;

        for (var i = 0; i < cupo; i++)
        {
            Assert.NotEqual(StatusCodes.Status429TooManyRequests, (await PostAsync(fabrica.Server, Oficina, ruta, cuerpo, cookie)).Estado);
        }

        AssertBloqueado(await PostAsync(fabrica.Server, Oficina, ruta, cuerpo, cookie));
        Assert.NotEqual(StatusCodes.Status429TooManyRequests, (await PostAsync(fabrica.Server, OtraOficina, ruta, cuerpo, cookie)).Estado);
    }

    /// <summary>
    /// Las pruebas de punta a punta usan un cupo de renovación mayor, porque todas salen de una misma conexión. Ese valor vive solo en
    /// su docker-compose: en cualquier otra configuración rige 60.
    /// </summary>
    [Fact]
    public void El_cupo_de_renovacion_es_60_y_solo_lo_sube_la_prueba_de_punta_a_punta()
    {
        const string Cupo = nameof(OpcionesLimiteIntentos.RenovacionPorIp);
        Assert.Equal(60, new OpcionesLimiteIntentos().RenovacionPorIp);

        var raiz = Repositorio();
        var api = Path.Combine(raiz, "src", "VitaeTech.Api");
        using (var ajustes = JsonDocument.Parse(File.ReadAllText(Path.Combine(api, "appsettings.json"))))
        {
            Assert.Equal(60, ajustes.RootElement.GetProperty("LimiteIntentos").GetProperty(Cupo).GetInt32());
        }

        string[] configuracion =
        [
            .. Directory.GetFiles(raiz, "docker-compose*.yml"), Path.Combine(raiz, ".env.example"), Path.Combine(api, "Dockerfile"),
            .. Directory.GetFiles(api, "appsettings*.json"), Path.Combine(api, "Properties", "launchSettings.json"),
            .. Directory.GetFiles(Path.Combine(raiz, ".github", "workflows"), "*.yml"),
        ];
        var loNombran = configuracion.Where(a => File.ReadAllText(a).Contains(Cupo, StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileName);
        Assert.Equal(["appsettings.json", "docker-compose.e2e.yml"], loNombran.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Un_login_bloqueado_no_bloquea_la_renovacion_de_sesion()
    {
        await using var fabrica = FabricaConCuposReales();
        for (var i = 0; i < 6; i++)
        {
            await LoginAsync(fabrica.Server, Oficina, "nadie@pruebas.test", ClaveIncorrecta);
        }

        var renovar = await PostAsync(fabrica.Server, Oficina, "/api/auth/refresh", new { }, "token-que-no-existe");

        Assert.Equal(StatusCodes.Status401Unauthorized, renovar.Estado);
    }

    [Fact]
    public async Task Un_cliente_registra_hasta_20_equipos_por_hora_y_el_admin_no_tiene_limite()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        var companera = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        await api.Datos.AsignarAsync(companera, empresa);
        await using var fabrica = FabricaConCuposReales();

        async Task<HttpClient> ComoAsync(Usuario usuario)
        {
            var http = fabrica.CreateClient();
            http.DefaultRequestHeaders.Authorization = (await api.ClienteComoAsync(usuario)).DefaultRequestHeaders.Authorization;
            return http;
        }

        var clienteHttp = await ComoAsync(cliente);
        // Un alta con datos no válidos no gasta cupo.
        Assert.Equal(HttpStatusCode.BadRequest, (await clienteHttp.PostAsJsonAsync("/api/equipos", new { empresaId = empresa.Id }, Http.Json)).StatusCode);
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await clienteHttp.PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(empresa.Id), Http.Json)).StatusCode);
        }

        var bloqueada = await clienteHttp.PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(empresa.Id), Http.Json);
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);
        Assert.InRange(bloqueada.Headers.RetryAfter!.Delta!.Value.TotalMinutes, 50, 60);
        Assert.Matches("Registraste 20 equipos en una hora, que es el máximo. Espera (5\\d|60) minutos", await bloqueada.Content.ReadAsStringAsync());

        // El cupo es de la persona, no de la empresa ni de la oficina.
        Assert.Equal(HttpStatusCode.Created, (await (await ComoAsync(companera)).PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(empresa.Id), Http.Json)).StatusCode);
        var admin = await ComoAsync(await api.Datos.CrearUsuarioAsync(Rol.Admin));
        for (var i = 0; i < 21; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/equipos", Cuerpos.Equipo(empresa.Id), Http.Json)).StatusCode);
        }
    }

    [Fact]
    public async Task El_cupo_de_altas_se_configura_y_el_mensaje_dice_cuanto_falta()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var reloj = new RelojAdelantable();
        await using var fabrica = api.Fabrica.WithWebHostBuilder(web =>
        {
            web.UseSetting("LimiteIntentos:AltasPorHora", "2");
            web.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(reloj));
        });
        var http = fabrica.CreateClient();
        http.DefaultRequestHeaders.Authorization = (await api.ClienteComoAsync(cliente)).DefaultRequestHeaders.Authorization;
        Task<HttpResponseMessage> RegistrarAsync() => http.PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(empresa.Id), Http.Json);

        Assert.Equal(HttpStatusCode.Created, (await RegistrarAsync()).StatusCode);
        reloj.Adelantar(TimeSpan.FromMinutes(20));
        Assert.Equal(HttpStatusCode.Created, (await RegistrarAsync()).StatusCode);

        // La hora corre desde el primer registro.
        reloj.Adelantar(TimeSpan.FromMinutes(25));
        var bloqueada = await RegistrarAsync();
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);
        Assert.InRange(bloqueada.Headers.RetryAfter!.Delta!.Value.TotalMinutes, 14, 15);
        Assert.Contains("Registraste 2 equipos en una hora, que es el máximo. Espera 15 minutos y", await bloqueada.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        reloj.Adelantar(TimeSpan.FromMinutes(15));
        Assert.Equal(HttpStatusCode.Created, (await RegistrarAsync()).StatusCode);
    }

    /// <summary>Adelanta solo el cronómetro de los límites; la hora del día, con la que vencen los tokens, no cambia.</summary>
    private sealed class RelojAdelantable : TimeProvider
    {
        private long _adelanto;

        public void Adelantar(TimeSpan tiempo) => _adelanto += (long)(tiempo.TotalSeconds * TimestampFrequency);

        public override long GetTimestamp() => base.GetTimestamp() + _adelanto;
    }

    private static void AssertBloqueado(Respuesta respuesta)
    {
        Assert.Equal(StatusCodes.Status429TooManyRequests, respuesta.Estado);
        Assert.True(int.TryParse(respuesta.RetryAfter, NumberStyles.None, CultureInfo.InvariantCulture, out var segundos));
        Assert.InRange(segundos, 1, 60);
        Assert.StartsWith("application/problem+json", respuesta.TipoContenido, StringComparison.Ordinal);
        using var problema = JsonDocument.Parse(respuesta.Cuerpo);
        Assert.Equal("Demasiados intentos", problema.RootElement.GetProperty("title").GetString());
        Assert.Contains($"Espera {segundos} {(segundos == 1 ? "segundo" : "segundos")} y", problema.RootElement.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    /// <summary>Los cupos de verdad, leídos de appsettings.json: si alguien los cambia ahí, estas pruebas lo notan.</summary>
    private WebApplicationFactory<Program> FabricaConCuposReales() =>
        api.Fabrica.WithWebHostBuilder(web =>
        {
            using var ajustes = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repositorio(), "src", "VitaeTech.Api", "appsettings.json")));
            foreach (var cupo in ajustes.RootElement.GetProperty("LimiteIntentos").EnumerateObject())
            {
                web.UseSetting($"LimiteIntentos:{cupo.Name}", cupo.Value.GetRawText());
            }
        });

    private static string Repositorio()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(carpeta.FullName, "VitaeTech.slnx")))
        {
            carpeta = carpeta.Parent ?? throw new InvalidOperationException("No está la raíz del repositorio.");
        }

        return carpeta.FullName;
    }

    private static Task<Respuesta> LoginAsync(TestServer server, string ip, string correo, string contrasena) =>
        PostAsync(server, ip, "/api/auth/login", new { correo, contrasena });

    private static async Task<Respuesta> PostAsync(TestServer server, string ip, string ruta, object cuerpo, string? cookie = null)
    {
        var contexto = await server.SendAsync(http =>
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(cuerpo, Http.Json);
            http.Request.Method = HttpMethods.Post;
            http.Request.Path = ruta;
            http.Request.ContentType = "application/json";
            http.Request.ContentLength = bytes.Length;
            http.Request.Body = new MemoryStream(bytes);
            http.Connection.RemoteIpAddress = IPAddress.Parse(ip);
            if (cookie is not null)
            {
                http.Request.Headers.Cookie = $"{VitaeTech.Api.Autenticacion.CookieSesion.Nombre}={cookie}";
            }
        });

        using var lector = new StreamReader(contexto.Response.Body);
        return new Respuesta(contexto.Response.StatusCode, contexto.Response.Headers.RetryAfter.ToString(),
            contexto.Response.ContentType ?? string.Empty, await lector.ReadToEndAsync());
    }

    private sealed record Respuesta(int Estado, string RetryAfter, string TipoContenido, string Cuerpo);
}
