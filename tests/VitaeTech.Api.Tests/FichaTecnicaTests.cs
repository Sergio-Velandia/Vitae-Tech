using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Tests;

/// <summary>Ficha técnica del equipo (RF-06) y la regla de nunca guardar claves de licencia ni contraseñas.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class FichaTecnicaTests(ApiFixture api)
{
    [Fact]
    public async Task Admin_registra_un_equipo_con_su_ficha_completa_y_la_lee()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ficha = Cuerpos.Ficha();
        ficha["fechaCompra"] = "2024-03-14";
        ficha["garantiaHasta"] = "2027-03-14";
        ficha["placaBase"] = "Lenovo 21AH";
        ficha["grafica"] = "Intel Iris Xe";
        ficha["fuente"] = "Adaptador USB-C de 65 W";
        ficha["red"] = "Wi-Fi 6 y Ethernet";
        ficha["perifericos"] = "Monitor de 24 pulgadas";
        ficha["estadoFisico"] = "regular";
        ficha["softwarePrincipal"] = "Office 2021 Hogar y Empresas";
        ficha["antivirus"] = "Microsoft Defender";
        ficha["licenciasAlDia"] = true;
        ficha["ubicacion"] = "Oficina 2, segundo piso";
        ficha["horarioUso"] = "Lunes a viernes, 8:00 a 17:00";

        var creado = await (await admin.PostAsJsonAsync("/api/equipos",
            Cuerpos.Equipo(empresa.Id).Con("tipo", "todo_en_uno").Con("ficha", ficha), Http.Json)).LeerAsync<EquipoDto>();
        var leido = await (await admin.GetAsync($"/api/equipos/{creado.Id}")).LeerAsync<EquipoDto>();

        Assert.Equal(TipoEquipo.TodoEnUno, leido.Tipo);
        var f = Assert.IsType<FichaTecnicaDto>(leido.Ficha);
        Assert.Equal("Intel Core i5-1235U", f.Procesador);
        Assert.Equal(16, f.RamGb);
        Assert.Equal(TipoAlmacenamiento.Ssd, f.AlmacenamientoTipo);
        Assert.Equal(512, f.AlmacenamientoGb);
        Assert.Equal("Área de contabilidad", f.AsignadoA);
        Assert.Equal(new DateOnly(2024, 3, 14), f.FechaCompra);
        Assert.Equal(new DateOnly(2027, 3, 14), f.GarantiaHasta);
        Assert.Equal(EstadoFisico.Regular, f.EstadoFisico);
        Assert.True(f.LicenciasAlDia);
        Assert.Equal("Lunes a viernes, 8:00 a 17:00", f.HorarioUso);
    }

    [Fact]
    public async Task Equipo_sin_serial_visible_se_registra_con_codigo_interno()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var equipo = await (await admin.PostAsJsonAsync("/api/equipos",
            Cuerpos.Equipo(empresa.Id).Con("serial", null).Con("codigoInterno", "  TREB-RECEP-01  "), Http.Json)).LeerAsync<EquipoDto>();

        Assert.Null(equipo.Serial);
        Assert.Equal("TREB-RECEP-01", equipo.CodigoInterno);
    }

    [Fact]
    public async Task Sin_serial_ni_codigo_interno_responde_400()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsJsonAsync("/api/equipos",
            Cuerpos.Equipo(empresa.Id).Con("serial", "   "), Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("código interno", await respuesta.Content.ReadAsStringAsync());
    }

    public static TheoryData<string, Func<Guid, Dictionary<string, object?>>> AltasIncompletas => new()
    {
        { "sin ficha", id => Cuerpos.Equipo(id).Con("ficha", null) },
        { "sin tipo", id => Cuerpos.Equipo(id).Con("tipo", null) },
        { "tipo que no es de cómputo", id => Cuerpos.Equipo(id).Con("tipo", "impresora") },
        { "sin procesador", id => Cuerpos.Equipo(id).Con("ficha", Cuerpos.Ficha().Con("procesador", null)) },
        { "sin sistema operativo", id => Cuerpos.Equipo(id).Con("ficha", Cuerpos.Ficha().Con("sistemaOperativo", null)) },
        { "sin uso principal", id => Cuerpos.Equipo(id).Con("ficha", Cuerpos.Ficha().Con("usoPrincipal", null)) },
        { "sin asignado", id => Cuerpos.Equipo(id).Con("ficha", Cuerpos.Ficha().Con("asignadoA", null)) },
        { "RAM en cero", id => Cuerpos.Equipo(id).Con("ficha", Cuerpos.Ficha().Con("ramGb", 0)) },
        { "sin tipo de almacenamiento", id => Cuerpos.Equipo(id).Con("ficha", Cuerpos.Ficha().Con("almacenamientoTipo", null)) },
        { "almacenamiento desconocido", id => Cuerpos.Equipo(id).Con("ficha", Cuerpos.Ficha().Con("almacenamientoTipo", "cinta")) },
        { "compra en el futuro", id => Cuerpos.Equipo(id).Con("ficha", Cuerpos.Ficha().Con("fechaCompra", "2999-01-01")) },
        { "garantía antes de la compra", id => Cuerpos.Equipo(id).Con("ficha",
            Cuerpos.Ficha().Con("fechaCompra", "2024-03-14").Con("garantiaHasta", "2023-01-01")) },
    };

    [Theory]
    [MemberData(nameof(AltasIncompletas))]
    public async Task Alta_con_datos_obligatorios_faltantes_o_invalidos_responde_400(string caso, Func<Guid, Dictionary<string, object?>> cuerpo)
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsJsonAsync("/api/equipos", cuerpo(empresa.Id), Http.Json);

        Assert.True(respuesta.StatusCode == HttpStatusCode.BadRequest, $"Caso '{caso}': llegó {(int)respuesta.StatusCode}");
        Assert.Equal(0, await ContarEquiposAsync(empresa.Id));
    }

    [Theory]
    [InlineData("ficha.softwarePrincipal", "Office 2021 AAAAA-BBBBB-CCCCC-DDDDD-EEEEE")]
    [InlineData("ficha.sistemaOperativo", "Windows 11 Pro ABCD-EFGH-IJKL-MNOP")]
    [InlineData("ficha.antivirus", "Antivirus de prueba, clave: 1234")]
    [InlineData("ficha.ubicacion", "Recepción, contraseña: gato123")]
    [InlineData("ficha.ubicacion", "Recepción, contrasena = gato123")]
    [InlineData("ficha.perifericos", "Impresora wifi, password=impresora1")]
    [InlineData("ficha.horarioUso", "PIN: 4321")]
    [InlineData("marca", "Lenovo pwd=admin")]
    [InlineData("modelo", "ThinkPad CLAVE = 12345")]
    [InlineData("serial", "QWERT-YUIOP-ASDFG-HJKLZ-XCVBN")]
    [InlineData("codigoQr", "VTVT-1111-2222-3333")]
    public async Task Un_texto_que_parece_clave_de_licencia_o_contrasena_se_rechaza(string campo, string valor)
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsJsonAsync("/api/equipos", ConCampo(Cuerpos.Equipo(empresa.Id), campo, valor), Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var errores = (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        var mensajes = errores.EnumerateObject()
            .Where(e => e.Name.Replace(".", "").Equals(campo.Replace(".", ""), StringComparison.OrdinalIgnoreCase))
            .SelectMany(e => e.Value.EnumerateArray().Select(m => m.GetString()));
        Assert.Contains(SinSecretosAttribute.Mensaje, mensajes);
        Assert.Equal(0, await ContarEquiposAsync(empresa.Id));
    }

    [Theory]
    [InlineData("ficha.softwarePrincipal", "Office 2021 Hogar y Empresas, Adobe Reader")]
    [InlineData("ficha.procesador", "Intel Core i5-1235U")]
    [InlineData("ficha.sistemaOperativo", "Windows 11 Pro")]
    [InlineData("ficha.antivirus", "Licencia vigente hasta 2027-03-14")]
    [InlineData("ficha.ubicacion", "Bodega 2-B, estante 3")]
    [InlineData("ficha.perifericos", "Teclado, mouse y lector de código de barras")]
    [InlineData("ficha.usoPrincipal", "Pines y claves de acceso del local no van aquí")]
    [InlineData("serial", "PF-3K9X2M")]
    [InlineData("serial", "SN-2024-0001-AB")]
    public async Task Textos_normales_no_se_confunden_con_claves(string campo, string valor)
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsJsonAsync("/api/equipos", ConCampo(Cuerpos.Equipo(empresa.Id), campo, valor), Http.Json);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
    }

    /// <summary>
    /// Guarda la regla para el futuro: si alguien agrega un campo de texto al alta y olvida la validación,
    /// esta prueba falla.
    /// </summary>
    [Theory]
    [InlineData(typeof(CrearEquipo))]
    [InlineData(typeof(DatosIdentificacion))]
    [InlineData(typeof(DatosMotivo))]
    [InlineData(typeof(DatosFicha))]
    [InlineData(typeof(ConfirmarEquipo))]
    [InlineData(typeof(NuevoServicio))]
    [InlineData(typeof(DatosDiagnostico))]
    [InlineData(typeof(DatosTratamiento))]
    [InlineData(typeof(DatosEntrega))]
    [InlineData(typeof(DatosCambio))]
    [InlineData(typeof(NuevaVersionInterna))]
    [InlineData(typeof(NuevaCorreccion))]
    [InlineData(typeof(CorreccionEtapa))]
    [InlineData(typeof(CorreccionCambio))]
    public void Todos_los_textos_que_se_guardan_pasan_por_la_validacion_sin_secretos(Type tipo)
    {
        var constructor = tipo.GetConstructors().Single();
        var sinValidar = constructor.GetParameters()
            .Where(p => p.ParameterType == typeof(string))
            .Where(p => p.GetCustomAttribute<SinSecretosAttribute>() is null)
            .Select(p => p.Name);

        Assert.Empty(sinValidar);
    }

    [Fact]
    public async Task La_ficha_tiene_el_mismo_aislamiento_que_su_equipo()
    {
        var (a, equiposA) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var (_, equiposB) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, a);

        // Por la API: ve la ficha de su equipo.
        var propio = await (await (await api.ClienteComoAsync(cliente)).GetAsync($"/api/equipos/{equiposA[0].Id}")).LeerAsync<EquipoDto>();
        Assert.NotNull(propio.Ficha);

        // Directo contra la tabla: el filtro global de la ficha no deja ver la de otra empresa.
        var opciones = new DbContextOptionsBuilder<VitaeDbContext>().UseNpgsql(api.CadenaConexion).UseSnakeCaseNamingConvention().Options;
        await using var db = new VitaeDbContext(opciones, new ContextoDePrueba(cliente.Id, AlcanceDatos.Empresas));
        var visibles = await db.Fichas.Select(f => f.EquipoId).ToListAsync();

        Assert.Contains(equiposA[0].Id, visibles);
        Assert.DoesNotContain(equiposB[0].Id, visibles);
    }

    private static Dictionary<string, object?> ConCampo(Dictionary<string, object?> equipo, string campo, string valor) =>
        campo.StartsWith("ficha.", StringComparison.Ordinal)
            ? equipo.Con("ficha", Cuerpos.Ficha().Con(campo["ficha.".Length..], valor))
            : equipo.Con(campo, valor);

    private async Task<int> ContarEquiposAsync(Guid empresaId)
    {
        await using var db = api.Datos.NuevoContexto();
        return await db.Equipos.CountAsync(e => e.EmpresaId == empresaId);
    }

    private sealed class ContextoDePrueba(Guid usuarioId, AlcanceDatos alcance) : IContextoUsuario
    {
        public Guid? UsuarioId => usuarioId;
        public AlcanceDatos Alcance => alcance;
    }
}
