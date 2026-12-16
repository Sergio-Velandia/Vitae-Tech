using System.Net;
using System.Net.Http.Json;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Empresas;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;
using VitaeTech.Api.Usuarios;

namespace VitaeTech.Api.Tests;

/// <summary>El flujo completo del admin a través de la API: empresa, cliente, membresía y equipo.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class CrudAdminTests(ApiFixture api)
{
    [Fact]
    public async Task Admin_crea_empresa_cliente_membresia_y_equipo_y_el_cliente_lo_ve()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var empresa = await (await admin.PostAsJsonAsync("/api/empresas",
            new { nombre = "Taller Ficticio", tipo = "persona_natural", contacto = "taller@pruebas.test" }, Http.Json))
            .LeerAsync<EmpresaDto>();
        Assert.Equal(TipoEmpresa.PersonaNatural, empresa.Tipo);

        var correo = $"Nuevo-{Guid.NewGuid():N}@Pruebas.Test";
        var cliente = await (await admin.PostAsJsonAsync("/api/usuarios",
            new { nombre = "Cliente Ficticio", correo, contrasena = "una-clave-larga-de-prueba" }, Http.Json))
            .LeerAsync<UsuarioDto>();
        Assert.Equal(Rol.Cliente, cliente.Rol);
        Assert.Equal(correo.ToLowerInvariant(), cliente.Correo);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/usuarios/{cliente.Id}/membresias/{empresa.Id}", null)).StatusCode);
        // Idempotente.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/usuarios/{cliente.Id}/membresias/{empresa.Id}", null)).StatusCode);

        var crear = await admin.PostAsJsonAsync("/api/equipos",
            new { empresaId = empresa.Id, tipo = "portátil", marca = "Lenovo", modelo = "T14", serial = "S-1" }, Http.Json);
        Assert.Equal(HttpStatusCode.Created, crear.StatusCode);
        var equipo = await crear.LeerAsync<EquipoDto>();
        Assert.StartsWith("VT-", equipo.CodigoQr);
        Assert.Equal(EstadoEquipo.Pendiente, equipo.Estado);
        Assert.Equal(api.Datos.Admin.Id, equipo.RegistradoPor);

        var editado = await (await admin.PutAsJsonAsync($"/api/equipos/{equipo.Id}",
            new { tipo = "portátil", marca = "Lenovo", modelo = "T14 Gen 3", serial = "S-1", estado = "activo" }, Http.Json))
            .LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.Activo, editado.Estado);

        // El cliente entra con la contraseña que le puso el admin y ve el equipo.
        var login = await api.LoginAsync(correo, "una-clave-larga-de-prueba");
        var tokens = await login.LeerAsync<VitaeTech.Api.Autenticacion.RespuestaTokens>();
        var vistos = await (await api.ClienteConToken(tokens.TokenAcceso).GetAsync("/api/equipos")).LeerAsync<List<EquipoDto>>();
        Assert.Equal(equipo.Id, Assert.Single(vistos).Id);

        // Ningún equipo se borra (RNF-03): ni siquiera el admin tiene un DELETE.
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await admin.DeleteAsync($"/api/equipos/{equipo.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/equipos/{equipo.Id}")).StatusCode);
    }

    [Fact]
    public async Task Correo_repetido_y_codigo_qr_repetido_dan_409()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var existente = await api.Datos.CrearUsuarioAsync();
        var duplicado = await admin.PostAsJsonAsync("/api/usuarios",
            new { nombre = "Otro", correo = existente.Correo.ToUpperInvariant(), contrasena = "una-clave-larga-de-prueba" }, Http.Json);
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);

        var (empresa, equipos) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var qrRepetido = await admin.PostAsJsonAsync("/api/equipos",
            new { empresaId = empresa.Id, codigoQr = equipos[0].CodigoQr, tipo = "portátil", marca = "X", modelo = "Y", serial = "Z" }, Http.Json);
        Assert.Equal(HttpStatusCode.Conflict, qrRepetido.StatusCode);
    }

    [Fact]
    public async Task Validaciones_basicas_responden_400()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var empresaSinTipo = await admin.PostAsJsonAsync("/api/empresas", new { nombre = "Sin tipo", contacto = "x@pruebas.test" }, Http.Json);
        var claveCorta = await admin.PostAsJsonAsync("/api/usuarios",
            new { nombre = "Corta", correo = $"c-{Guid.NewGuid():N}@pruebas.test", contrasena = "corta" }, Http.Json);
        var empresaInexistente = await admin.PostAsJsonAsync("/api/equipos",
            new { empresaId = Guid.NewGuid(), tipo = "portátil", marca = "X", modelo = "Y", serial = "Z" }, Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, empresaSinTipo.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, claveCorta.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empresaInexistente.StatusCode);
    }

    [Fact]
    public async Task El_admin_no_recibe_membresias_ni_puede_desactivarse_a_si_mismo()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var empresa = await api.Datos.CrearEmpresaAsync();

        var membresia = await admin.PutAsync($"/api/usuarios/{api.Datos.Admin.Id}/membresias/{empresa.Id}", null);
        var desactivarse = await admin.DeleteAsync($"/api/usuarios/{api.Datos.Admin.Id}");

        Assert.Equal(HttpStatusCode.BadRequest, membresia.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, desactivarse.StatusCode);
    }

    [Fact]
    public async Task Desactivar_una_empresa_oculta_sus_equipos_a_sus_clientes()
    {
        var (empresa, _) = await api.Datos.CrearEmpresaConEquiposAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);
        Assert.Equal(2, (await (await http.GetAsync("/api/equipos")).LeerAsync<List<EquipoDto>>()).Count);

        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/empresas/{empresa.Id}")).StatusCode);

        Assert.Empty(await (await http.GetAsync("/api/equipos")).LeerAsync<List<EquipoDto>>());
        var empresaDto = await (await admin.GetAsync($"/api/empresas/{empresa.Id}")).LeerAsync<EmpresaDto>();
        Assert.False(empresaDto.Activa);
    }
}
