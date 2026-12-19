using System.Net;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Aislamiento entre empresas. Estas pruebas deben fallar si alguien quita o debilita el filtro global.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public sealed class AislamientoTests(ApiFixture api)
{
    [Fact]
    public async Task Cliente_de_A_no_ve_equipos_de_B_en_el_listado()
    {
        var (a, equiposA) = await api.Datos.CrearEmpresaConEquiposAsync();
        var (_, equiposB) = await api.Datos.CrearEmpresaConEquiposAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, a);

        var vistos = await ListarAsync(await api.ClienteComoAsync(cliente));

        Assert.Equal(Ids(equiposA), vistos.Select(e => e.Id).Order());
        Assert.DoesNotContain(vistos, e => equiposB.Any(b => b.Id == e.Id));
    }

    [Fact]
    public async Task Cliente_de_A_recibe_404_al_pedir_por_id_un_equipo_de_B()
    {
        var a = await api.Datos.CrearEmpresaAsync();
        var (_, equiposB) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, a);

        var respuesta = await (await api.ClienteComoAsync(cliente)).GetAsync($"/api/equipos/{equiposB[0].Id}");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task Cliente_con_membresia_en_A_y_C_ve_ambas_pero_no_B()
    {
        var (a, equiposA) = await api.Datos.CrearEmpresaConEquiposAsync();
        var (b, equiposB) = await api.Datos.CrearEmpresaConEquiposAsync();
        var (c, equiposC) = await api.Datos.CrearEmpresaConEquiposAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, a, c);
        var http = await api.ClienteComoAsync(cliente);

        var todos = await ListarAsync(http);
        Assert.Equal(Ids(equiposA.Concat(equiposC)), todos.Select(e => e.Id).Order());

        // Filtro opcional por empresa.
        Assert.Equal(Ids(equiposC), (await ListarAsync(http, c.Id)).Select(e => e.Id).Order());
        Assert.Empty(await ListarAsync(http, b.Id));

        // Por id: A y C sí, B no.
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/equipos/{equiposA[0].Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/equipos/{equiposC[0].Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/equipos/{equiposB[0].Id}")).StatusCode);
    }

    [Fact]
    public async Task Quitar_una_membresia_corta_el_acceso_de_inmediato()
    {
        var (a, equiposA) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, a);
        var http = await api.ClienteComoAsync(cliente);
        Assert.Single(await ListarAsync(http));

        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var quitar = await admin.DeleteAsync($"/api/usuarios/{cliente.Id}/membresias/{a.Id}");
        Assert.Equal(HttpStatusCode.NoContent, quitar.StatusCode);

        // Mismo token, siguiente petición: ya no ve nada.
        Assert.Empty(await ListarAsync(http));
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/equipos/{equiposA[0].Id}")).StatusCode);
    }

    [Fact]
    public async Task Admin_ve_equipos_de_todas_las_empresas()
    {
        var (a, equiposA) = await api.Datos.CrearEmpresaConEquiposAsync();
        var (b, equiposB) = await api.Datos.CrearEmpresaConEquiposAsync();
        var (inactiva, equiposInactiva) = await api.Datos.CrearEmpresaConEquiposAsync(activa: false);
        var http = await api.ClienteComoAsync(api.Datos.Admin);

        // Por empresa: el listado completo va por páginas y la base de pruebas es compartida.
        Assert.Equal(Ids(equiposA), (await ListarAsync(http, a.Id)).Select(e => e.Id).Order());
        Assert.Equal(Ids(equiposB), (await ListarAsync(http, b.Id)).Select(e => e.Id).Order());
        Assert.Equal(Ids(equiposInactiva), (await ListarAsync(http, inactiva.Id)).Select(e => e.Id).Order());
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/equipos/{equiposB[0].Id}")).StatusCode);
    }

    [Fact]
    public async Task Cliente_cuya_unica_empresa_esta_inactiva_no_ve_ningun_equipo()
    {
        var (inactiva, equipos) = await api.Datos.CrearEmpresaConEquiposAsync(activa: false);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, inactiva);
        var http = await api.ClienteComoAsync(cliente);

        Assert.Empty(await ListarAsync(http));
        Assert.Empty(await ListarAsync(http, inactiva.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/equipos/{equipos[0].Id}")).StatusCode);
    }

    [Fact]
    public async Task Sin_alcance_explicito_el_contexto_no_ve_nada()
    {
        // Denegado por defecto: el admin se salta el filtro solo porque su rol lo concede, no por omisión.
        await api.Datos.CrearEmpresaConEquiposAsync();
        await using var db = new VitaeDbContext(
            new DbContextOptionsBuilder<VitaeDbContext>()
                .UseNpgsql(api.CadenaConexion)
                .UseSnakeCaseNamingConvention()
                .Options,
            new ContextoFijo(AlcanceDatos.Ninguno));

        Assert.Equal(0, await db.Equipos.CountAsync());
        Assert.Equal(0, await db.Empresas.CountAsync());
    }

    private static async Task<IReadOnlyList<EquipoDto>> ListarAsync(HttpClient http, Guid? empresaId = null)
    {
        var ruta = empresaId is null ? "/api/equipos" : $"/api/equipos?empresaId={empresaId}";
        return await (await http.GetAsync(ruta)).LeerElementosAsync<EquipoDto>();
    }

    private static IOrderedEnumerable<Guid> Ids(IEnumerable<VitaeTech.Api.Dominio.Equipo> equipos) =>
        equipos.Select(e => e.Id).Order();

    private sealed class ContextoFijo(AlcanceDatos alcance) : IContextoUsuario
    {
        public Guid? UsuarioId => Guid.NewGuid();
        public AlcanceDatos Alcance => alcance;
    }
}
