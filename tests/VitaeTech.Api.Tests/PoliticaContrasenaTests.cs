using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using VitaeTech.Api.Tests.Infra;
using VitaeTech.Api.Usuarios;

namespace VitaeTech.Api.Tests;

/// <summary>Qué contraseñas se rechazan, en las tres rutas que definen una, y que ningún mensaje ni registro las repite.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class PoliticaContrasenaTests(ApiFixture api)
{
    private sealed record Caso(string Contrasena, string? Nombre, string? Correo, string? Falla);

    private static readonly Dictionary<string, string> _mensajes = new()
    {
        ["corta"] = PoliticaContrasena.Corta,
        ["nombre"] = PoliticaContrasena.Nombre,
        ["correo"] = PoliticaContrasena.Correo,
        ["aplicacion"] = PoliticaContrasena.Aplicacion,
        ["repetida"] = PoliticaContrasena.Repetida,
        ["secuencia"] = PoliticaContrasena.Secuencia,
        ["comun"] = PoliticaContrasena.Comun,
    };

    [Fact]
    public void Los_casos_compartidos_con_la_app_dan_lo_mismo()
    {
        var casos = JsonSerializer.Deserialize<List<Caso>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "casos-contrasena.json")), JsonSerializerOptions.Web)!;

        Assert.Equal(_mensajes.Keys.Order(), casos.Select(c => c.Falla).OfType<string>().Distinct().Order());
        var distintos = casos
            .Select(c => (c.Contrasena, Esperado: c.Falla is null ? null : _mensajes[c.Falla],
                Dio: PoliticaContrasena.Revisar(c.Contrasena, c.Nombre ?? string.Empty, c.Correo ?? string.Empty)))
            .Where(c => c.Esperado != c.Dio).ToList();
        Assert.Empty(distintos);
    }

    [Theory]
    [InlineData("Zoila come mangos", PoliticaContrasena.Nombre)]
    [InlineData("el gran pajarito vuela", PoliticaContrasena.Correo)]
    [InlineData("viva la vitae siempre", PoliticaContrasena.Aplicacion)]
    [InlineData("zapatos rojos 1234", PoliticaContrasena.Secuencia)]
    [InlineData("Contraseña2026!", PoliticaContrasena.Comun)]
    public async Task Las_tres_rutas_que_definen_una_contrasena_rechazan_las_faciles_y_dicen_por_que(string facil, string motivo)
    {
        const string Buena = "tres loros verdes cantan";
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var correo = $"pajarito.{Guid.NewGuid():N}@ejemplo.test";
        object Nuevo(string contrasena) => new { nombre = "Zoila Ficticia", correo, contrasena, personaAutorizo = true };

        await RechazaAsync(admin.PostAsJsonAsync("/api/usuarios", Nuevo(facil), Http.Json), "Contrasena");
        var usuario = await (await admin.PostAsJsonAsync("/api/usuarios", Nuevo(Buena), Http.Json)).LeerAsync<UsuarioDto>();

        await RechazaAsync(admin.PutAsJsonAsync($"/api/usuarios/{usuario.Id}",
            new { nombre = usuario.Nombre, correo, activo = true, nuevaContrasena = facil, version = usuario.Version }, Http.Json), "NuevaContrasena");

        var empresa = await api.Datos.CrearEmpresaAsync();
        (await admin.PutAsync($"/api/usuarios/{usuario.Id}/membresias/{empresa.Id}", null)).EnsureSuccessStatusCode();
        var enlace = (await (await admin.PostAsync($"/api/usuarios/{usuario.Id}/invitacion", null)).LeerAsync<InvitacionDto>()).Enlace;
        var token = enlace[(enlace.IndexOf("#token=", StringComparison.Ordinal) + 7)..];
        var versionAviso = await api.Datos.VersionDelAvisoAsync();
        Task<HttpResponseMessage> AceptarAsync(string contrasena) =>
            api.ClienteAnonimo().PostAsJsonAsync("/api/invitaciones/aceptar", new { token, contrasena, versionAviso, acepto = true }, Http.Json);
        await RechazaAsync(AceptarAsync(facil), "Contrasena");

        // Ni la contraseña cambió, ni el enlace se gastó.
        Assert.Equal(HttpStatusCode.OK, (await api.LoginAsync(correo, Buena)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AceptarAsync("una jirafa toma limonada")).StatusCode);

        async Task RechazaAsync(Task<HttpResponseMessage> peticion, string campo)
        {
            var respuesta = await peticion;
            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(motivo, Assert.Single(cuerpo.GetProperty("errors").GetProperty(campo).EnumerateArray()).GetString());
            Assert.DoesNotContain(facil, cuerpo.ToString(), StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Quien ya tiene una contraseña que hoy no pasaría sigue entrando: la regla es solo para definir una.</summary>
    [Fact]
    public async Task Iniciar_sesion_no_revisa_la_politica()
    {
        var cliente = await api.Datos.CrearUsuarioAsync();
        await using (var db = api.Datos.NuevoContexto())
        {
            var vieja = db.Usuarios.Single(u => u.Id == cliente.Id);
            vieja.HashContrasena = new Microsoft.AspNetCore.Identity.PasswordHasher<Dominio.Usuario>().HashPassword(vieja, "contraseña1234");
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.OK, (await api.LoginAsync(cliente.Correo, "contraseña1234")).StatusCode);
    }

    /// <summary>ASP.NET escribe los argumentos de cada acción en su registro detallado, con el ToString de cada uno.</summary>
    [Fact]
    public void Lo_que_llega_con_una_contrasena_o_un_token_no_se_puede_escribir_en_un_registro()
    {
        var llegan = typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(Microsoft.AspNetCore.Mvc.ControllerBase).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .SelectMany(m => m.GetParameters()).Select(p => p.ParameterType).Distinct()
            .Where(t => t.GetProperties().Any(p => p.Name.Contains("Contrasena", StringComparison.Ordinal) || p.Name.Contains("Token", StringComparison.Ordinal)))
            .Where(t => t.Assembly == typeof(Program).Assembly).ToList();

        Assert.Contains(typeof(AceptarInvitacion), llegan);
        Assert.Empty(llegan.Where(t => t.GetMethod("ToString", Type.EmptyTypes)!.IsDefined(typeof(CompilerGeneratedAttribute))).Select(t => t.Name));
    }
}
