using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;
using VitaeTech.Api.Usuarios;

namespace VitaeTech.Api.Tests;

/// <summary>
/// RF-04: el admin invita a un cliente con un enlace de un solo uso y con vencimiento, sin correo; el cliente define
/// su contraseña con ese enlace.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public sealed class InvitacionesTests(ApiFixture api)
{
    private const string ContrasenaNueva = "mi-clave-nueva-de-prueba";
    private const string MensajeEnlace = "El enlace de invitación no es válido o ya venció. Pide al técnico un enlace nuevo.";

    [Fact]
    public async Task El_admin_invita_a_un_cliente_y_este_define_su_contrasena_y_entra()
    {
        var (empresa, equipos) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var correo = $"invitada-{Guid.NewGuid():N}@pruebas.test";

        // Se crea sin contraseña: no puede entrar con nada, y responde igual que un correo inexistente.
        var cliente = await (await admin.PostAsJsonAsync("/api/usuarios", new { nombre = "Invitada Ficticia", correo, personaAutorizo = true }, Http.Json))
            .LeerAsync<UsuarioDto>();
        Assert.False(cliente.TieneContrasena);
        var sinContrasena = await api.LoginAsync(correo, "cualquier-cosa-larga");
        Assert.Equal(HttpStatusCode.Unauthorized, sinContrasena.StatusCode);
        Assert.Contains("El correo o la contraseña no son correctos.", await sinContrasena.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/usuarios/{cliente.Id}/membresias/{empresa.Id}", null)).StatusCode);
        var respuesta = await admin.PostAsync($"/api/usuarios/{cliente.Id}/invitacion", null);
        var invitacion = await respuesta.LeerAsync<InvitacionDto>();

        Assert.StartsWith($"{ApiFixture.UrlFrontend}/invitacion#token=", invitacion.Enlace);
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
        Assert.InRange(invitacion.ExpiraEn, DateTimeOffset.UtcNow.AddHours(71), DateTimeOffset.UtcNow.AddHours(73));

        // Solo se guarda el hash del token.
        var token = Token(invitacion);
        await using (var db = api.Datos.NuevoContexto())
        {
            var guardada = await db.Invitaciones.SingleAsync(i => i.UsuarioId == cliente.Id);
            Assert.Equal(ServicioTokens.Hashear(token), guardada.HashToken);
            Assert.DoesNotContain(token, guardada.HashToken, StringComparison.Ordinal);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await AceptarAsync(token, ContrasenaNueva, await api.Datos.VersionDelAvisoAsync())).StatusCode);

        var tokens = await (await api.LoginAsync(correo, ContrasenaNueva)).LeerAsync<RespuestaTokens>();
        var vistos = await (await api.ClienteConToken(tokens.TokenAcceso).GetAsync("/api/equipos")).LeerElementosAsync<EquipoDto>();
        Assert.Equal(equipos[0].Id, Assert.Single(vistos).Id);
        Assert.True((await (await admin.GetAsync($"/api/usuarios/{cliente.Id}")).LeerAsync<UsuarioDto>()).TieneContrasena);
    }

    [Fact]
    public async Task Un_enlace_usado_vencido_anulado_o_falso_responde_el_mismo_400()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var usado = await InvitarClienteAsync(admin);
        Assert.Equal(HttpStatusCode.NoContent, (await AceptarAsync(usado.Token, ContrasenaNueva)).StatusCode);

        var vencido = await InvitarClienteAsync(admin);
        await using (var db = api.Datos.NuevoContexto())
        {
            var hash = ServicioTokens.Hashear(vencido.Token);
            await db.Invitaciones.Where(i => i.HashToken == hash).ExecuteUpdateAsync(s => s
                .SetProperty(i => i.CreadaEn, DateTimeOffset.UtcNow.AddHours(-80))
                .SetProperty(i => i.ExpiraEn, DateTimeOffset.UtcNow.AddMinutes(-1)));
        }

        // Generar un enlace nuevo anula el anterior.
        var anulado = await InvitarClienteAsync(admin);
        var nuevo = Token(await (await admin.PostAsync($"/api/usuarios/{anulado.Usuario.Id}/invitacion", null)).LeerAsync<InvitacionDto>());

        var respuestas = new[]
        {
            await AceptarAsync(usado.Token, "otra-clave-distinta-larga"),
            await AceptarAsync(vencido.Token, ContrasenaNueva),
            await AceptarAsync(anulado.Token, ContrasenaNueva),
            await AceptarAsync("token-inventado-que-no-existe", ContrasenaNueva),
        };
        foreach (var respuesta in respuestas)
        {
            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            Assert.Contains(MensajeEnlace, await respuesta.Content.ReadAsStringAsync());
        }

        // El segundo uso no cambió la contraseña; el enlace más nuevo sí sirve.
        Assert.Equal(HttpStatusCode.OK, (await api.LoginAsync(usado.Usuario.Correo, ContrasenaNueva)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.LoginAsync(usado.Usuario.Correo, "otra-clave-distinta-larga")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AceptarAsync(nuevo, ContrasenaNueva)).StatusCode);
    }

    /// <summary>
    /// Dos peticiones con el mismo enlace llegan juntas al UPDATE que lo marca como usado (la barrera las retiene
    /// hasta que las dos llegan). Una gana; la otra recibe el 400 de enlace no válido y su contraseña no queda.
    /// </summary>
    [Fact]
    public async Task Aceptar_la_misma_invitacion_dos_veces_a_la_vez_una_gana_y_la_otra_recibe_400()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var invitado = await InvitarClienteAsync(admin);
        var claves = new[] { "primera-clave-de-prueba", "segunda-clave-de-prueba" };

        api.Barrera.ArmarParaComando(sql => sql.Contains("UPDATE invitacion", StringComparison.Ordinal)
            && sql.Contains("usada_en =", StringComparison.Ordinal), participantes: 2);
        var respuestas = await Task.WhenAll(claves.Select(clave => AceptarAsync(invitado.Token, clave)));

        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.BadRequest], respuestas.Select(r => r.StatusCode).Order());
        var perdedora = Array.FindIndex(respuestas, r => r.StatusCode == HttpStatusCode.BadRequest);
        Assert.Contains(MensajeEnlace, await respuestas[perdedora].Content.ReadAsStringAsync());

        // Solo queda la contraseña de la ganadora.
        Assert.Equal(HttpStatusCode.OK, (await api.LoginAsync(invitado.Usuario.Correo, claves[1 - perdedora])).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.LoginAsync(invitado.Usuario.Correo, claves[perdedora])).StatusCode);
    }

    [Fact]
    public async Task Una_contrasena_corta_responde_400_y_no_gasta_el_enlace()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var invitado = await InvitarClienteAsync(admin);

        var corta = await AceptarAsync(invitado.Token, "corta");
        Assert.Equal(HttpStatusCode.BadRequest, corta.StatusCode);
        Assert.Contains("al menos 12 caracteres", await corta.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await AceptarAsync(invitado.Token, ContrasenaNueva)).StatusCode);
    }

    [Fact]
    public async Task Un_usuario_desactivado_no_puede_usar_su_enlace_hasta_que_lo_reactiven()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var invitado = await InvitarClienteAsync(admin);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/usuarios/{invitado.Usuario.Id}")).StatusCode);

        var desactivado = await AceptarAsync(invitado.Token, ContrasenaNueva);
        Assert.Equal(HttpStatusCode.BadRequest, desactivado.StatusCode);
        Assert.Contains(MensajeEnlace, await desactivado.Content.ReadAsStringAsync());

        // El intento no gastó el enlace: al reactivarlo, sirve.
        var reactivar = await admin.PutAsJsonAsync($"/api/usuarios/{invitado.Usuario.Id}",
            new { nombre = invitado.Usuario.Nombre, correo = invitado.Usuario.Correo, activo = true }, Http.Json);
        Assert.Equal(HttpStatusCode.OK, reactivar.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AceptarAsync(invitado.Token, ContrasenaNueva)).StatusCode);
    }

    [Fact]
    public async Task Definir_la_contrasena_con_un_enlace_cierra_las_sesiones_abiertas()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var sesion = await api.IniciarSesionAsync(cliente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var token = Token(await (await admin.PostAsync($"/api/usuarios/{cliente.Id}/invitacion", null)).LeerAsync<InvitacionDto>());
        Assert.Equal(HttpStatusCode.NoContent, (await AceptarAsync(token, ContrasenaNueva)).StatusCode);

        var renovar = await api.RenovarAsync(sesion.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, renovar.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.LoginAsync(cliente.Correo, DatosDePrueba.Contrasena)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.LoginAsync(cliente.Correo, ContrasenaNueva)).StatusCode);
    }

    [Fact]
    public async Task Solo_se_invita_a_usuarios_activos_y_a_clientes_con_empresa()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var sinEmpresa = await api.Datos.CrearUsuarioAsync();
        var conEmpresaInactiva = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(conEmpresaInactiva, await api.Datos.CrearEmpresaAsync(activa: false));
        var inactivo = await api.Datos.CrearUsuarioAsync(activo: false);
        await api.Datos.AsignarAsync(inactivo, await api.Datos.CrearEmpresaAsync());

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/usuarios/{sinEmpresa.Id}/invitacion", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/usuarios/{conEmpresaInactiva.Id}/invitacion", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/usuarios/{inactivo.Id}/invitacion", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/api/usuarios/{Guid.NewGuid()}/invitacion", null)).StatusCode);

        await using var db = api.Datos.NuevoContexto();
        var ids = new[] { sinEmpresa.Id, conEmpresaInactiva.Id, inactivo.Id };
        Assert.False(await db.Invitaciones.AnyAsync(i => ids.Contains(i.UsuarioId)));
    }

    [Fact]
    public async Task Un_cliente_no_puede_generar_enlaces_de_invitacion()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);

        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsync($"/api/usuarios/{cliente.Id}/invitacion", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await api.ClienteAnonimo().PostAsync($"/api/usuarios/{cliente.Id}/invitacion", null)).StatusCode);
    }

    private async Task<(Usuario Usuario, string Token)> InvitarClienteAsync(HttpClient admin)
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(usuario, await api.Datos.CrearEmpresaAsync());
        var invitacion = await (await admin.PostAsync($"/api/usuarios/{usuario.Id}/invitacion", null)).LeerAsync<InvitacionDto>();
        return (usuario, Token(invitacion));
    }

    /// <param name="token">El del enlace.</param>
    /// <param name="contrasena">La nueva.</param>
    /// <param name="aviso">La versión del aviso que autoriza, si marca la casilla.</param>
    private Task<HttpResponseMessage> AceptarAsync(string token, string contrasena, int? aviso = null) =>
        api.ClienteAnonimo().PostAsJsonAsync("/api/invitaciones/aceptar",
            new { token, contrasena, versionAviso = aviso, acepto = aviso is not null }, Http.Json);

    private static string Token(InvitacionDto invitacion) => invitacion.Enlace[(invitacion.Enlace.IndexOf("#token=", StringComparison.Ordinal) + 7)..];
}
