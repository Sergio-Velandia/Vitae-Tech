using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

[Collection(ColeccionApi.Nombre)]
public sealed class AutenticacionTests(ApiFixture api)
{
    [Fact]
    public async Task Login_correcto_entrega_tokens_y_me_muestra_las_empresas_del_cliente()
    {
        var cliente = await api.Datos.CrearUsuarioAsync();
        var a = await api.Datos.CrearEmpresaAsync();
        var c = await api.Datos.CrearEmpresaAsync();
        await api.Datos.AsignarAsync(cliente, a, c);

        var tokens = await api.IniciarSesionAsync(cliente);
        Assert.False(string.IsNullOrWhiteSpace(tokens.TokenAcceso));
        Assert.False(string.IsNullOrWhiteSpace(tokens.RefreshToken));

        var me = await (await api.ClienteConToken(tokens.TokenAcceso).GetAsync("/api/auth/me")).LeerAsync<RespuestaMe>();
        Assert.Equal(cliente.Id, me.Id);
        Assert.Equal(Rol.Cliente, me.Rol);
        Assert.Equal(new[] { a.Id, c.Id }.Order(), me.Empresas.Select(e => e.Id).Order());
    }

    [Fact]
    public async Task Me_del_admin_no_trae_empresas()
    {
        var cliente = await api.ClienteComoAsync(api.Datos.Admin);
        var me = await (await cliente.GetAsync("/api/auth/me")).LeerAsync<RespuestaMe>();
        Assert.Equal(Rol.Admin, me.Rol);
        Assert.Empty(me.Empresas);
    }

    [Fact]
    public async Task Clave_incorrecta_y_correo_inexistente_dan_el_mismo_401_y_el_mismo_mensaje()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();

        var claveMala = await api.LoginAsync(usuario.Correo, "no-es-la-contrasena");
        var correoInexistente = await api.LoginAsync($"nadie-{Guid.NewGuid():N}@pruebas.test", DatosDePrueba.Contrasena);

        Assert.Equal(HttpStatusCode.Unauthorized, claveMala.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, correoInexistente.StatusCode);
        var p1 = await claveMala.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json);
        var p2 = await correoInexistente.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json);
        Assert.Equal(p1!.Title, p2!.Title);
        Assert.Equal(p1.Detail, p2.Detail);
    }

    [Fact]
    public async Task Usuario_inactivo_no_puede_iniciar_sesion()
    {
        var inactivo = await api.Datos.CrearUsuarioAsync(activo: false);
        var respuesta = await api.LoginAsync(inactivo.Correo, DatosDePrueba.Contrasena);
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal(await MensajeDeCredencialesMalasAsync(), (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json))!.Detail);
    }

    [Fact]
    public async Task Usuario_con_datos_borrados_no_puede_iniciar_sesion()
    {
        var borrado = await api.Datos.CrearUsuarioAsync(datosBorradosEn: DateTimeOffset.UtcNow);
        var respuesta = await api.LoginAsync(borrado.Correo, DatosDePrueba.Contrasena);
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("/api/auth/me")]
    [InlineData("/api/equipos")]
    [InlineData("/api/empresas")]
    public async Task Sin_token_responde_401(string ruta)
    {
        var respuesta = await api.ClienteAnonimo().GetAsync(ruta);
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Token_vencido_responde_401()
    {
        var admin = api.Datos.Admin;
        var vencido = FirmarToken(admin, ApiFixture.ClaveJwtPruebas, expira: DateTime.UtcNow.AddMinutes(-1));

        var respuesta = await api.ClienteConToken(vencido).GetAsync("/api/equipos");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Token_firmado_con_otra_clave_responde_401()
    {
        var falso = FirmarToken(api.Datos.Admin, "otra-clave-que-no-es-la-del-servidor-1234567890", DateTime.UtcNow.AddMinutes(10));
        var respuesta = await api.ClienteConToken(falso).GetAsync("/api/equipos");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Desactivar_al_usuario_invalida_su_token_vigente()
    {
        var cliente = await api.Datos.CrearUsuarioAsync();
        var http = await api.ClienteComoAsync(cliente);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/auth/me")).StatusCode);

        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/usuarios/{cliente.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Refresh_rota_el_token_y_el_anterior_ya_no_sirve()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var inicial = await api.IniciarSesionAsync(usuario);

        var renovada = await (await RenovarAsync(inicial.RefreshToken)).LeerAsync<RespuestaTokens>();
        Assert.NotEqual(inicial.RefreshToken, renovada.RefreshToken);

        var me = await api.ClienteConToken(renovada.TokenAcceso).GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Reusar_un_refresh_token_rotado_revoca_toda_la_cadena_del_usuario()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var sesionA = await api.IniciarSesionAsync(usuario);   // por ejemplo, el portátil
        var sesionB = await api.IniciarSesionAsync(usuario);   // por ejemplo, el celular

        var rotada = await (await RenovarAsync(sesionA.RefreshToken)).LeerAsync<RespuestaTokens>();

        // Alguien presenta el refresh token viejo (ya rotado): reuso.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync(sesionA.RefreshToken)).StatusCode);

        // Se revocó todo: ni el sucesor legítimo ni la otra sesión pueden renovar.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync(rotada.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync(sesionB.RefreshToken)).StatusCode);

        await using var db = api.Datos.NuevoContexto();
        var activos = await db.RefreshTokens.CountAsync(r => r.UsuarioId == usuario.Id && r.RevocadoEn == null);
        Assert.Equal(0, activos);
    }

    [Fact]
    public async Task Refresh_token_inventado_responde_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync("esto-no-es-un-refresh-token")).StatusCode);
    }

    private Task<HttpResponseMessage> RenovarAsync(string refreshToken) =>
        api.ClienteAnonimo().PostAsJsonAsync("/api/auth/refresh", new { refreshToken }, Http.Json);

    private async Task<string?> MensajeDeCredencialesMalasAsync()
    {
        var respuesta = await api.LoginAsync($"nadie-{Guid.NewGuid():N}@pruebas.test", "x");
        return (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json))!.Detail;
    }

    private static string FirmarToken(Usuario usuario, string clave, DateTime expira) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "vitae-tech",
            Audience = "vitae-tech-api",
            IssuedAt = expira.AddMinutes(-15),
            NotBefore = expira.AddMinutes(-15),
            Expires = expira,
            Claims = new Dictionary<string, object>
            {
                [ClaimsVitae.Sub] = usuario.Id.ToString(),
                [ClaimsVitae.Rol] = usuario.Rol == Rol.Admin ? ValoresRol.Admin : ValoresRol.Cliente,
            },
            SigningCredentials = new SigningCredentials(ServicioTokens.ClaveDeFirma(clave), SecurityAlgorithms.HmacSha256),
        });
}
