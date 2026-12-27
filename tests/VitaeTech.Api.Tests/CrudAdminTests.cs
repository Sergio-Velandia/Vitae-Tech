using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Empresas;
using VitaeTech.Api.Historial;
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
            new { nombre = "Cliente Ficticio", correo, contrasena = "una-clave-larga-de-prueba", personaAutorizo = true }, Http.Json))
            .LeerAsync<UsuarioDto>();
        Assert.Equal(Rol.Cliente, cliente.Rol);
        Assert.Equal(correo.ToLowerInvariant(), cliente.Correo);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/usuarios/{cliente.Id}/membresias/{empresa.Id}", null)).StatusCode);
        // Idempotente.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/usuarios/{cliente.Id}/membresias/{empresa.Id}", null)).StatusCode);

        var crear = await admin.PostAsJsonAsync("/api/equipos", Cuerpos.Equipo(empresa.Id), Http.Json);
        Assert.Equal(HttpStatusCode.Created, crear.StatusCode);
        var equipo = await crear.LeerAsync<EquipoDto>();
        Assert.StartsWith("VT-", equipo.CodigoQr);
        // Lo registra el técnico: no necesita revisión y queda activo de una vez.
        Assert.Equal(EstadoEquipo.Activo, equipo.Estado);
        await using (var db = api.Datos.NuevoContexto())
        {
            Assert.Equal(api.Datos.Admin.Id, await db.Equipos.Where(e => e.Id == equipo.Id).Select(e => e.RegistradoPor).SingleAsync());
        }

        // No hay edición libre de un equipo: las correcciones llegan con eventos (Fase 3).
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await admin.PutAsJsonAsync($"/api/equipos/{equipo.Id}",
            new { tipo = "portatil", marca = "Lenovo", modelo = "T14 Gen 3", serial = "S-1" }, Http.Json)).StatusCode);

        // El cliente entra con la contraseña que le puso el admin y ve el equipo.
        var login = await api.LoginAsync(correo, "una-clave-larga-de-prueba");
        var tokens = await login.LeerAsync<VitaeTech.Api.Autenticacion.RespuestaTokens>();
        var comoCliente = api.ClienteConToken(tokens.TokenAcceso);
        Assert.Equal(HttpStatusCode.NoContent, (await comoCliente.PostAsJsonAsync("/api/privacidad/autorizacion",
            new { versionAviso = await api.Datos.VersionDelAvisoAsync(), acepto = true }, Http.Json)).StatusCode);
        var vistos = await (await comoCliente.GetAsync("/api/equipos")).LeerElementosAsync<EquipoDto>();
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
            new { nombre = "Otro", correo = existente.Correo.ToUpperInvariant(), contrasena = "una-clave-larga-de-prueba", personaAutorizo = true }, Http.Json);
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);

        var (empresa, equipos) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var qrRepetido = await admin.PostAsJsonAsync("/api/equipos",
            Cuerpos.Equipo(empresa.Id).Con("codigoQr", equipos[0].CodigoQr), Http.Json);
        Assert.Equal(HttpStatusCode.Conflict, qrRepetido.StatusCode);
    }

    [Fact]
    public async Task Validaciones_basicas_responden_400()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var empresaSinTipo = await admin.PostAsJsonAsync("/api/empresas", new { nombre = "Sin tipo", contacto = "x@pruebas.test" }, Http.Json);
        var claveCorta = await admin.PostAsJsonAsync("/api/usuarios",
            new { nombre = "Corta", correo = $"c-{Guid.NewGuid():N}@pruebas.test", contrasena = "corta", personaAutorizo = true }, Http.Json);
        var empresaInexistente = await admin.PostAsJsonAsync("/api/equipos",
            Cuerpos.Equipo(Guid.NewGuid()), Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, empresaSinTipo.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, claveCorta.StatusCode);
        // Una empresa que no existe responde igual que una ajena para un cliente: 404.
        Assert.Equal(HttpStatusCode.NotFound, empresaInexistente.StatusCode);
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

    /// <summary>RF-05: desactivar a un cliente corta su acceso sin borrar nada de lo que registró.</summary>
    [Fact]
    public async Task Desactivar_un_cliente_corta_su_acceso_y_conserva_su_historial()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        var companera = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        await api.Datos.AsignarAsync(companera, empresa);
        var sesion = await api.IniciarSesionAsync(cliente);
        var http = api.ClienteConToken(sesion.TokenAcceso);
        var equipo = await (await http.PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(empresa.Id), Http.Json)).LeerAsync<EquipoDto>();
        Assert.Equal(HttpStatusCode.OK,
            (await http.PostAsJsonAsync($"/api/equipos/{equipo.Id}/baja", new { motivo = "Se registró por error." }, Http.Json)).StatusCode);

        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/usuarios/{cliente.Id}")).StatusCode);

        // Sin acceso: ni el token vigente, ni renovar, ni iniciar sesión.
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/equipos")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await api.RenovarAsync(sesion.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.LoginAsync(cliente.Correo, DatosDePrueba.Contrasena)).StatusCode);

        // Su historial sigue: la compañera de empresa ve el equipo y los eventos firmados por el cliente desactivado.
        var vista = await api.ClienteComoAsync(companera);
        Assert.Equal(EstadoEquipo.DeBaja, (await (await vista.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>()).Estado);
        var eventos = await (await vista.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Equal([TipoEvento.Alta, TipoEvento.Baja], eventos.Select(e => e.Tipo));
        Assert.All(eventos, e => Assert.Equal(cliente.Nombre, e.AutorNombre));

        // Y el usuario existe, inactivo, con sus membresías.
        var usuario = await (await admin.GetAsync($"/api/usuarios/{cliente.Id}")).LeerAsync<UsuarioDto>();
        Assert.False(usuario.Activo);
        Assert.Equal([empresa.Id], usuario.EmpresaIds);
    }

    [Fact]
    public async Task Desactivar_una_empresa_oculta_sus_equipos_a_sus_clientes()
    {
        var (empresa, _) = await api.Datos.CrearEmpresaConEquiposAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);
        Assert.Equal(2, (await (await http.GetAsync("/api/equipos")).LeerElementosAsync<EquipoDto>()).Count);

        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/empresas/{empresa.Id}")).StatusCode);

        Assert.Empty(await (await http.GetAsync("/api/equipos")).LeerElementosAsync<EquipoDto>());
        var empresaDto = await (await admin.GetAsync($"/api/empresas/{empresa.Id}")).LeerAsync<EmpresaDto>();
        Assert.False(empresaDto.Activa);
    }
}
