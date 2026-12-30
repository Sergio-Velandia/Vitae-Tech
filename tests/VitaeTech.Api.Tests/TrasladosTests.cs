using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Traslado de un equipo a otra empresa (RF-20). Todo lo que se escribe mientras el equipo es de la primera empresa lleva una marca
/// única ("MARCAA" y un número), igual que sus personas y su nombre: la segunda no puede recibir ninguna, por ninguna ruta.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public sealed class TrasladosTests(ApiFixture api)
{
    private const string Marca = "MARCAA";
    private const string Diagnostico = "LLEGADAB Enciende y funciona bien.";

    /// <summary>Un equipo con de todo en la primera empresa, y las personas de cada una.</summary>
    private sealed record Escena(
        Empresa Anterior, Empresa Nueva, Usuario DeLaAnterior, Usuario DeLaNueva, Usuario DeLasDos, HttpClient Admin,
        Guid EquipoId, string Codigo, Guid OtroEquipoId, string OtroCodigo, Guid ServicioId, Guid EvidenciaId, string Serial);

    [Fact]
    public async Task La_empresa_nueva_no_recibe_nada_de_la_anterior_por_ninguna_ruta()
    {
        var e = await PrepararAsync();
        // Control: las marcas están donde deben, y el recorrido las encuentra con la primera empresa.
        var antes = await RecorrerAsync(await api.ClienteComoAsync(e.DeLaAnterior), e);
        foreach (var ruta in new[] { "api/equipos/{id:guid}", "api/equipos/{equipoId:guid}/historial", "api/equipos/{id:guid}/historial.pdf", "api/servicios/{id:guid}", "api/servicios/{id:guid}/orden.pdf" })
        {
            Assert.Contains(antes, r => r.Plantilla == ruta && r.Texto.Contains(Marca, StringComparison.Ordinal));
        }

        var traslado = await TrasladarAsync(e);

        foreach (var cliente in new[] { e.DeLaNueva, e.DeLasDos })
        {
            var respuestas = await RecorrerAsync(await api.ClienteComoAsync(cliente), e, traslado.Id);
            // Quien está en las dos empresas sigue viendo el otro equipo de la primera, así que aquí solo cuenta el trasladado.
            var delEquipo = respuestas.Where(r => cliente == e.DeLaNueva || r.Ruta.Contains(e.EquipoId.ToString(), StringComparison.Ordinal)
                || r.Ruta.Contains(e.Codigo, StringComparison.Ordinal)).ToList();
            string[] prohibido =
            [
                Marca, e.Anterior.Nombre, e.DeLaAnterior.Nombre, e.DeLaAnterior.Id.ToString(), e.OtroCodigo, e.OtroEquipoId.ToString(),
                e.ServicioId.ToString(), e.EvidenciaId.ToString(),
            ];
            var fugas = delEquipo.SelectMany(r => prohibido.Where(p => r.Texto.Contains(p, StringComparison.Ordinal)).Select(p => $"{r.Ruta}: {p}"));
            Assert.Empty(fugas);
            // Y no es que no vea nada: tiene la ficha, el historial y su PDF, con el diagnóstico.
            Assert.Contains(delEquipo, r => r.Plantilla == "api/equipos/{id:guid}" && r.Estado == HttpStatusCode.OK);
            Assert.Contains(delEquipo, r => r.Plantilla == "api/equipos/{equipoId:guid}/historial" && r.Texto.Contains("LLEGADAB", StringComparison.Ordinal));
            Assert.Contains(delEquipo, r => r.Plantilla == "api/equipos/{id:guid}/historial.pdf" && r.Texto.Contains("LLEGADAB", StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// Lo mismo, ruta por ruta y con lo que el recorrido no ve: la búsqueda con texto, los filtros de la lista y la foto, que es una imagen.
    /// </summary>
    [Fact]
    public async Task La_empresa_nueva_ruta_por_ruta()
    {
        var e = await PrepararAsync();
        var ana = await api.ClienteComoAsync(e.DeLaAnterior);
        string[] deLaAnterior =
        [
            $"/api/servicios/{e.ServicioId}", $"/api/servicios/{e.ServicioId}/orden.pdf", $"/api/evidencias/{e.EvidenciaId}/contenido",
            $"/api/equipos/{e.EquipoId}/foto",
        ];
        // Control: antes del traslado, su empresa abre las cuatro.
        foreach (var ruta in deLaAnterior)
        {
            Assert.Equal(HttpStatusCode.OK, (await ana.GetAsync(ruta)).StatusCode);
        }

        await TrasladarAsync(e);
        var bruno = await api.ClienteComoAsync(e.DeLaNueva);

        // Servicio, orden, evidencia y foto: no existen.
        foreach (var ruta in deLaAnterior)
        {
            var respuesta = await bruno.GetAsync(ruta);
            Assert.True(respuesta.StatusCode == HttpStatusCode.NotFound, $"{ruta}: {(int)respuesta.StatusCode}");
        }

        // Ficha (también por el código del QR), etiqueta, línea de vida y PDF: responden, sin nada de la anterior.
        string[] prohibido = [Marca, e.Anterior.Nombre, e.DeLaAnterior.Nombre, e.OtroCodigo, e.ServicioId.ToString(), e.EvidenciaId.ToString()];
        foreach (var ruta in new[]
        {
            $"/api/equipos/{e.EquipoId}", $"/api/equipos/codigo/{e.Codigo}", $"/api/equipos/{e.EquipoId}/etiqueta",
            $"/api/equipos/{e.EquipoId}/historial?tamano=100", $"/api/equipos/{e.EquipoId}/historial.pdf",
        })
        {
            var respuesta = await bruno.GetAsync(ruta);
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            var texto = await Pdf.TextoDeRespuestaAsync(respuesta);
            Assert.All(prohibido, p => Assert.DoesNotContain(p, texto));
        }

        // Lista, filtros y búsqueda: solo sale el equipo trasladado, y ningún dato de la anterior sirve para encontrar algo.
        async Task<List<EquipoDto>> ListaAsync(string consulta)
        {
            var respuesta = await bruno.GetAsync($"/api/equipos?tamano=100{consulta}");
            Assert.All(prohibido, p => Assert.DoesNotContain(p, respuesta.Content.ReadAsStringAsync().Result));
            return (await respuesta.LeerAsync<ListaDeEquipos>()).Elementos;
        }

        foreach (var consulta in new[] { "", "&estado=activo", $"&buscar={e.Codigo}", $"&empresaId={e.Nueva.Id}" })
        {
            Assert.Equal(e.EquipoId, Assert.Single(await ListaAsync(consulta)).Id);
        }

        foreach (var consulta in new[]
        {
            $"&buscar={e.OtroCodigo}", $"&buscar={Marca}", $"&buscar=Persona{Marca}", $"&buscar=Interno{Marca}",
            $"&buscar={Uri.EscapeDataString(e.Anterior.Nombre)}", $"&empresaId={e.Anterior.Id}", "&atencion=en_curso",
        })
        {
            Assert.Empty(await ListaAsync(consulta));
        }
    }

    /// <summary>
    /// Desde cuándo lo tenía la anterior también es dato suyo. Todo lo de antes es de 2019: ese año no puede llegarle a la nueva.
    /// </summary>
    [Fact]
    public async Task La_empresa_nueva_no_recibe_ninguna_fecha_de_antes_del_traslado()
    {
        var registro = new DateTimeOffset(2019, 3, 7, 15, 0, 0, TimeSpan.Zero);
        var (anterior, nueva, tercera) = (await api.Datos.CrearEmpresaAsync(), await api.Datos.CrearEmpresaAsync(), await api.Datos.CrearEmpresaAsync());
        var (ana, bruno) = (await api.Datos.CrearUsuarioAsync(), await api.Datos.CrearUsuarioAsync());
        await api.Datos.AsignarAsync(ana, anterior);
        await api.Datos.AsignarAsync(bruno, nueva);
        // Uno con un servicio terminado y otro que nunca tuvo: sin servicios, la fecha de registro era la que se mostraba.
        var equipo = await api.Datos.CrearEquipoAsync(anterior, ajustar: q => q.RegistradoEn = registro);
        var sinServicios = await api.Datos.CrearEquipoAsync(anterior, ajustar: q => q.RegistradoEn = registro);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var servicio = await (await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios", new
        {
            loQueBuscaCliente = "Revisar el equipo (prueba)",
            fecha = registro.AddDays(1),
            diagnostico = new { diagnostico = "Sin novedad", solucionPropuesta = "Ninguna", fecha = registro.AddDays(1) },
            tratamiento = new { loQueSeHizo = "Limpieza", motivo = "Tenía polvo", fecha = registro.AddDays(1) },
            entrega = new { fecha = registro.AddDays(1) },
        }, Http.Json)).LeerAsync<ServicioDto>();
        var e = new Escena(anterior, nueva, ana, bruno, bruno, admin, equipo.Id, equipo.CodigoQr, sinServicios.Id, sinServicios.CodigoQr, servicio.Id, Guid.Empty, equipo.Serial!);
        static List<string> DeAntes(IEnumerable<(string Plantilla, string Ruta, HttpStatusCode Estado, string Texto)> respuestas) =>
            [.. respuestas.Where(r => r.Texto.Contains("2019-03", StringComparison.Ordinal) || r.Texto.Contains("marzo de 2019", StringComparison.Ordinal)).Select(r => r.Ruta)];
        async Task<List<Guid>> SinServicioAsync(Usuario cliente) =>
            [.. (await (await (await api.ClienteComoAsync(cliente)).GetAsync("/api/equipos?atencion=sin_servicio&tamano=100")).LeerAsync<ListaDeEquipos>()).Elementos.Select(q => q.Id)];
        // Control: a su primera empresa sí le llegan, y el recorrido las encuentra.
        var antes = DeAntes(await RecorrerAsync(await api.ClienteComoAsync(ana), e));
        Assert.Contains(antes, r => r.StartsWith("/api/equipos?", StringComparison.Ordinal));
        Assert.Contains(antes, r => r.Contains("historial.pdf", StringComparison.Ordinal));
        Assert.Equal([equipo.Id, sinServicios.Id], (await SinServicioAsync(ana)).Order());

        await TrasladarAsync(e);
        await TrasladarAsync(e with { EquipoId = sinServicios.Id });

        Assert.Empty(DeAntes(await RecorrerAsync(await api.ClienteComoAsync(bruno), e)));
        Assert.Empty(await SinServicioAsync(bruno));
        // Lo que dice en su lugar: desde cuándo es de su empresa.
        var paraBruno = await (await (await api.ClienteComoAsync(bruno)).GetAsync($"/api/equipos/{sinServicios.Id}")).LeerAsync<EquipoDto>();
        Assert.Null(paraBruno.RegistradoEn);
        Assert.InRange(paraBruno.EnLaEmpresaDesde, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow);
        // El técnico conserva las dos; el PDF que saca es para la empresa y no trae la primera.
        var paraElTecnico = await (await admin.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>();
        Assert.Equal(registro, paraElTecnico.RegistradoEn);
        var pdf = await PdfAsync(admin, $"/api/equipos/{equipo.Id}/historial.pdf");
        Assert.Contains("En esta empresa desde", pdf);
        Assert.DoesNotContain("2019", pdf);

        // Si sigue a una tercera, el PDF para la segunda tampoco la trae; el de la primera sí, porque es suya.
        var segundo = await TrasladarAsync(e, Cuerpo(tercera.Id));
        var deLaSegunda = await PdfAsync(admin, $"/api/traslados/{segundo.Id}/historial.pdf");
        Assert.Contains("En esta empresa desde", deLaSegunda);
        Assert.DoesNotContain("2019", deLaSegunda);
        var primero = (await (await admin.GetAsync($"/api/equipos/{equipo.Id}/traslados")).LeerAsync<List<TrasladoReservadoDto>>())[^1];
        var deLaPrimera = await PdfAsync(admin, $"/api/traslados/{primero.Id}/historial.pdf");
        Assert.Contains("Registrado el", deLaPrimera);
        Assert.Contains("7 de marzo de 2019", deLaPrimera);
    }

    [Fact]
    public async Task La_empresa_anterior_pierde_el_acceso_por_todas_las_rutas()
    {
        var e = await PrepararAsync();
        var traslado = await TrasladarAsync(e);
        var http = await api.ClienteComoAsync(e.DeLaAnterior);

        foreach (var ruta in new[]
        {
            $"/api/equipos/{e.EquipoId}", $"/api/equipos/codigo/{e.Codigo}", $"/api/equipos/{e.EquipoId}/etiqueta", $"/api/equipos/{e.EquipoId}/foto",
            $"/api/equipos/{e.EquipoId}/historial", $"/api/equipos/{e.EquipoId}/historial.pdf", $"/api/servicios/{e.ServicioId}",
            $"/api/servicios/{e.ServicioId}/orden.pdf", $"/api/evidencias/{e.EvidenciaId}/contenido",
        })
        {
            var respuesta = await http.GetAsync(ruta);
            Assert.True(respuesta.StatusCode == HttpStatusCode.NotFound, $"{ruta}: {(int)respuesta.StatusCode}");
        }

        // Tampoco se entera de a dónde fue ni de cómo llegó, por ninguna otra ruta.
        string[] prohibido = [e.Nueva.Nombre, e.Nueva.Id.ToString(), "LLEGADAB", e.Codigo, e.EquipoId.ToString()];
        var fugas = (await RecorrerAsync(http, e, traslado.Id))
            .SelectMany(r => prohibido.Where(p => r.Texto.Contains(p, StringComparison.Ordinal)).Select(p => $"{r.Ruta}: {p}"));
        Assert.Empty(fugas);
    }

    [Fact]
    public async Task Una_pieza_que_paso_entre_los_dos_equipos_se_sigue_viendo_sin_nombrar_al_otro()
    {
        var e = await PrepararAsync();
        var http = await api.ClienteComoAsync(e.DeLaAnterior);
        async Task<CambioDto> PiezaAsync(HttpClient quien) =>
            (await (await quien.GetAsync($"/api/equipos/{e.OtroEquipoId}/historial?tamano=100")).LeerAsync<ListaDeEventos>())
                .Elementos.Single(x => x.Tipo == TipoEvento.CambioComponente).Cambio!;
        var antes = await PiezaAsync(http);
        Assert.Equal((e.Codigo, e.ServicioId, e.OtroCodigo), (antes.EquipoCodigo, antes.ServicioId, antes.EquipoOrigenCodigo));

        await TrasladarAsync(e);

        var despues = await PiezaAsync(http);
        Assert.Equal((null, null, null), (despues.EquipoCodigo, despues.ServicioId, despues.NumeroOrden));
        Assert.Equal((e.OtroCodigo, antes.Componente), (despues.EquipoOrigenCodigo, despues.Componente));
        var pdf = Pdf.Texto(await http.GetByteArrayAsync($"/api/equipos/{e.OtroEquipoId}/historial.pdf"));
        Assert.Contains("Pieza que salió de este equipo", pdf);
        Assert.Contains("otro equipo, en un servicio de ese equipo.", pdf);
        Assert.DoesNotContain(e.Codigo, pdf);
        // Quien está en las dos empresas puede ver los dos equipos, pero ese registro es de la anterior y no los relaciona. El PDF que
        // saca el técnico tampoco: es para la empresa.
        Assert.Null((await PiezaAsync(await api.ClienteComoAsync(e.DeLasDos))).EquipoCodigo);
        Assert.DoesNotContain(e.Codigo, await PdfAsync(e.Admin, $"/api/equipos/{e.OtroEquipoId}/historial.pdf"));
        // En la app, el técnico sí ve de qué equipo se trata.
        Assert.Equal(e.Codigo, (await PiezaAsync(e.Admin)).EquipoCodigo);
    }

    [Fact]
    public async Task Si_vuelve_recupera_lo_suyo_y_no_lo_del_periodo_intermedio()
    {
        var e = await PrepararAsync();
        var http = await api.ClienteComoAsync(e.DeLaAnterior);
        async Task<HashSet<Guid>> IdsAsync(HttpClient quien) =>
            (await (await quien.GetAsync($"/api/equipos/{e.EquipoId}/historial?tamano=100")).LeerAsync<ListaDeEventos>()).Elementos.Select(x => x.Id).ToHashSet();
        var suyos = await IdsAsync(http);
        await TrasladarAsync(e);
        var intermedio = await (await e.Admin.PostAsJsonAsync($"/api/equipos/{e.EquipoId}/servicios", new
        {
            loQueBuscaCliente = "Revisión del periodo intermedio",
            diagnostico = new { diagnostico = "Sin novedad", solucionPropuesta = "Ninguna" },
            tratamiento = new { loQueSeHizo = "Limpieza", motivo = "Tenía polvo" },
            entrega = new { },
        }, Http.Json)).LeerAsync<ServicioDto>();

        var vuelta = await TrasladarAsync(e, Cuerpo(e.Anterior.Id).Con("diagnostico", "VUELTA Llega igual."));

        Assert.Equal(suyos.Append(vuelta.Id).ToHashSet(), await IdsAsync(http));
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/servicios/{intermedio.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/servicios/{e.ServicioId}")).StatusCode);
        // El técnico ve los dos traslados y toda la vida del equipo.
        var traslados = await (await e.Admin.GetAsync($"/api/equipos/{e.EquipoId}/traslados")).LeerAsync<List<TrasladoReservadoDto>>();
        Assert.Equal([(e.Nueva.Id, e.Anterior.Id), (e.Anterior.Id, e.Nueva.Id)], traslados.Select(t => (t.EmpresaOrigenId, t.EmpresaDestinoId)));
        Assert.Superset(suyos.Append(intermedio.Id).ToHashSet(), await IdsAsync(e.Admin));
    }

    [Fact]
    public async Task Lo_reservado_solo_lo_ve_el_tecnico()
    {
        var e = await PrepararAsync();
        var traslado = await TrasladarAsync(e);
        Assert.Equal(($"{Marca} Vendieron el equipo.", e.Anterior.Nombre, e.Nueva.Nombre),
            (traslado.Motivo, traslado.EmpresaOrigenNombre, traslado.EmpresaDestinoNombre));

        foreach (var cliente in new[] { e.DeLaAnterior, e.DeLaNueva, e.DeLasDos })
        {
            // Las dos capas: la ruta responde 403 y, aunque alguien la abriera, el filtro global no deja ver la fila.
            var http = await api.ClienteComoAsync(cliente);
            foreach (var ruta in new[] { $"/api/equipos/{e.EquipoId}/traslados", $"/api/equipos/{e.EquipoId}/traslados/componentes-cambiados", $"/api/traslados/{traslado.Id}/historial.pdf" })
            {
                Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync(ruta)).StatusCode);
            }

            Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsJsonAsync($"/api/equipos/{e.EquipoId}/traslados", Cuerpo(e.Anterior.Id), Http.Json)).StatusCode);
            await using var db = api.ContextoCon(AlcanceDatos.Empresas, cliente.Id);
            Assert.False(await db.TrasladosReservados.AnyAsync());
            Assert.Equal(cliente != e.DeLaAnterior, await db.Traslados.AnyAsync(t => t.EventoId == traslado.Id));
        }

        await using var sinAlcance = api.ContextoCon(AlcanceDatos.Ninguno);
        Assert.False(await sinAlcance.TrasladosReservados.AnyAsync() || await sinAlcance.Traslados.AnyAsync() || await sinAlcance.PiezasMovidas.AnyAsync());
    }

    [Fact]
    public async Task Lo_que_no_se_vuelve_a_escribir_queda_vacio()
    {
        var e = await PrepararAsync();
        await TrasladarAsync(e);

        var equipo = await (await e.Admin.GetAsync($"/api/equipos/{e.EquipoId}")).LeerAsync<EquipoDto>();

        Assert.Equal((e.Nueva.Id, e.Codigo, e.Serial, null, false), (equipo.EmpresaId, equipo.CodigoQr, equipo.Serial, equipo.CodigoInterno, equipo.TieneFoto));
        Assert.Equal((null, null, null, null), (equipo.Ficha!.LicenciasAlDia, equipo.Ficha.Antivirus, equipo.Ficha.Ubicacion, equipo.Ficha.HorarioUso));
        Assert.Equal(("Área de contabilidad", "Contabilidad"), (equipo.Ficha.AsignadoA, equipo.Ficha.UsoPrincipal));

        // La ficha de ese día queda guardada para el PDF, sin a quién estaba asignado (Ley 1581).
        await using var db = api.Datos.NuevoContexto();
        var guardado = (await db.TrasladosReservados.SingleAsync(t => t.EmpresaOrigenId == e.Anterior.Id)).DatosAnteriores;
        Assert.Contains("Antivirus" + Marca, guardado);
        Assert.DoesNotContain("asignadoA", guardado, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Persona" + Marca, guardado);
        // La foto anterior no se borra: es de la primera empresa.
        Assert.True(await db.Adjuntos.AnyAsync(a => a.EquipoId == e.EquipoId && a.EmpresaId == e.Anterior.Id && a.TipoContenido.StartsWith("image/")));
    }

    [Fact]
    public async Task El_pdf_de_la_empresa_anterior_llega_hasta_ese_dia_y_no_delata_el_traslado()
    {
        var e = await PrepararAsync();
        var alSalir = await PdfAsync(e.Admin, $"/api/equipos/{e.EquipoId}/historial.pdf");
        var traslado = await TrasladarAsync(e);
        // Después del traslado: una corrección y una evidencia de su servicio, y un servicio de la empresa nueva.
        (await e.Admin.PostAsJsonAsync($"/api/equipos/{e.EquipoId}/correcciones", new
        {
            motivo = "POSTERIOR motivo",
            etapa = new { servicioId = e.ServicioId, etapa = "ingreso", loQueBuscaCliente = "POSTERIOR texto corregido", fecha = DateTimeOffset.UtcNow.AddDays(-30) },
        }, Http.Json)).EnsureSuccessStatusCode();
        (await e.Admin.PostAsync($"/api/servicios/{e.ServicioId}/evidencias",
            AdjuntosTests.Formulario("resultado_herramienta", "Informe"u8.ToArray(), "POSTERIOR evidencia"))).EnsureSuccessStatusCode();
        (await e.Admin.PostAsJsonAsync($"/api/equipos/{e.EquipoId}/servicios", new { loQueBuscaCliente = "POSTERIOR servicio" }, Http.Json)).EnsureSuccessStatusCode();

        var respuesta = await e.Admin.GetAsync($"/api/traslados/{traslado.Id}/historial.pdf");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Matches($"^historial-{e.Codigo}-hasta-\\d{{4}}-\\d{{2}}-\\d{{2}}\\.pdf$", respuesta.Content.Headers.ContentDisposition!.FileNameStar ?? respuesta.Content.Headers.ContentDisposition.FileName);
        var pdf = await respuesta.Content.ReadAsByteArrayAsync();
        var texto = Pdf.Texto(pdf);

        foreach (var esperado in new[] { e.Anterior.Nombre, e.Codigo, "Registros hasta el", "Antivirus" + Marca, "Hecho" + Marca, "Pieza" + Marca, "Evidencia" + Marca, "los conserva el técnico" })
        {
            Assert.Contains(esperado, texto);
        }

        foreach (var prohibido in new[] { e.Nueva.Nombre, "LLEGADAB", "POSTERIOR", "Contabilidad", "raslado", "otra empresa", "http", "/equipos/", "Vendieron", "Estado Activo", "Persona" + Marca })
        {
            Assert.DoesNotContain(prohibido, texto, StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain(e.Nueva.Nombre, string.Join(" ", Pdf.Metadatos(pdf)));
        // Control: el de antes de salir sí llevaba el QR y el enlace; este no.
        Assert.Contains("/equipos/", alSalir);
        Assert.ThrowsAny<Exception>(() => Pdf.Qr(pdf));
        Assert.Equal(HttpStatusCode.NotFound, (await e.Admin.GetAsync($"/api/traslados/{Guid.NewGuid()}/historial.pdf")).StatusCode);
    }

    [Fact]
    public async Task El_pdf_de_la_empresa_nueva_empieza_en_el_traslado_tambien_si_lo_saca_el_tecnico()
    {
        var e = await PrepararAsync();
        await TrasladarAsync(e);

        var delTecnico = await PdfAsync(e.Admin, $"/api/equipos/{e.EquipoId}/historial.pdf");
        var deLaClienta = await PdfAsync(await api.ClienteComoAsync(e.DeLaNueva), $"/api/equipos/{e.EquipoId}/historial.pdf");

        foreach (var texto in new[] { delTecnico, deLaClienta })
        {
            Assert.Contains("Este equipo tiene registros de cuando estuvo en otra empresa. No se incluyen.", texto);
            Assert.Contains("LLEGADAB", texto);
            Assert.Contains("1 evento", texto);
            Assert.DoesNotContain(Marca, texto);
            Assert.DoesNotContain(e.Anterior.Nombre, texto);
        }
    }

    [Fact]
    public async Task La_orden_de_un_servicio_anterior_sigue_a_nombre_de_la_empresa_que_lo_llevo()
    {
        var e = await PrepararAsync();
        await TrasladarAsync(e);

        var orden = await PdfAsync(e.Admin, $"/api/servicios/{e.ServicioId}/orden.pdf");

        Assert.Contains(e.Anterior.Nombre, orden);
        Assert.Contains("Interno" + Marca, orden);
        Assert.DoesNotContain(e.Nueva.Nombre, orden);
    }

    [Fact]
    public async Task La_lista_propuesta_no_trae_ningun_texto_escrito()
    {
        var e = await PrepararAsync();

        var respuesta = await e.Admin.GetAsync($"/api/equipos/{e.EquipoId}/traslados/componentes-cambiados");
        var texto = await respuesta.Content.ReadAsStringAsync();
        var cambios = await respuesta.LeerAsync<List<ComponenteCambiadoDto>>();

        Assert.Equal([(ClaseCambio.Hardware, CampoFicha.RamGb), (ClaseCambio.Software, null)],
            cambios.Select(c => (c.Clase, c.CampoFicha)).OrderBy(c => c.Clase));
        Assert.All(cambios, c => Assert.NotEqual(default, c.Fecha));
        Assert.DoesNotContain(Marca, texto);
        Assert.Equal(["campoFicha", "clase", "fecha"], JsonDocument.Parse(texto).RootElement[0].EnumerateObject().Select(p => p.Name).Order());
    }

    [Theory]
    [InlineData("servicio abierto", HttpStatusCode.Conflict, "Registra la entrega")]
    [InlineData("pendiente", HttpStatusCode.Conflict, "pendiente")]
    [InlineData("rechazado", HttpStatusCode.Conflict, "rechazado")]
    [InlineData("de baja", HttpStatusCode.Conflict, "de_baja")]
    [InlineData("misma empresa", HttpStatusCode.BadRequest, "ya es de esa empresa")]
    [InlineData("empresa inactiva", HttpStatusCode.Conflict, "inactiva")]
    [InlineData("empresa que no existe", HttpStatusCode.NotFound, "No existe una empresa")]
    [InlineData("equipo que no existe", HttpStatusCode.NotFound, "No existe un equipo")]
    [InlineData("sin serial ni código interno", HttpStatusCode.BadRequest, "no tiene serial")]
    [InlineData("sin motivo", HttpStatusCode.BadRequest, "Escribe el motivo")]
    [InlineData("sin diagnóstico", HttpStatusCode.BadRequest, "Escribe cómo se entrega")]
    [InlineData("sin ficha", HttpStatusCode.BadRequest, "ficha técnica completa")]
    [InlineData("con una clave en el diagnóstico", HttpStatusCode.BadRequest, "contraseña")]
    public async Task Los_casos_que_no_se_pueden_trasladar_lo_explican_y_no_cambian_nada(string caso, HttpStatusCode esperado, string explicacion)
    {
        var origen = await api.Datos.CrearEmpresaAsync();
        var destino = await api.Datos.CrearEmpresaAsync(activa: caso != "empresa inactiva");
        var estado = caso switch
        {
            "pendiente" => EstadoEquipo.Pendiente,
            "rechazado" => EstadoEquipo.Rechazado,
            "de baja" => EstadoEquipo.DeBaja,
            _ => EstadoEquipo.Activo,
        };
        var equipo = await api.Datos.CrearEquipoAsync(origen, estado, ajustar: q =>
        {
            if (caso.StartsWith("sin serial", StringComparison.Ordinal))
            {
                (q.Serial, q.CodigoInterno) = (null, "INT-ANTERIOR");
            }
        });
        if (caso == "servicio abierto")
        {
            await api.Datos.CrearServicioAsync(equipo);
        }

        var cuerpo = caso switch
        {
            "misma empresa" => Cuerpo(origen.Id),
            "empresa que no existe" => Cuerpo(Guid.NewGuid()),
            "sin motivo" => Cuerpo(destino.Id).Con("motivo", null),
            "sin diagnóstico" => Cuerpo(destino.Id).Con("diagnostico", null),
            "sin ficha" => Cuerpo(destino.Id).Con("ficha", null),
            "con una clave en el diagnóstico" => Cuerpo(destino.Id).Con("diagnostico", "La contraseña: hola1234"),
            _ => Cuerpo(destino.Id),
        };
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsJsonAsync($"/api/equipos/{(caso == "equipo que no existe" ? Guid.NewGuid() : equipo.Id)}/traslados", cuerpo, Http.Json);

        var texto = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync()).RootElement.ToString();
        Assert.True(respuesta.StatusCode == esperado, $"{(int)respuesta.StatusCode}: {texto}");
        Assert.Contains(explicacion, JsonSerializer.Deserialize<JsonElement>(texto).GetRawText().Replace("\\u00F1", "ñ", StringComparison.OrdinalIgnoreCase)
            .Replace("\\u00E9", "é", StringComparison.OrdinalIgnoreCase).Replace("\\u00F3", "ó", StringComparison.OrdinalIgnoreCase));
        await using var db = api.Datos.NuevoContexto();
        Assert.Equal(origen.Id, await db.Equipos.Where(q => q.Id == equipo.Id).Select(q => q.EmpresaId).SingleAsync());
        Assert.False(await db.Eventos.AnyAsync(x => x.EquipoId == equipo.Id && x.Tipo == TipoEvento.Traslado));
    }

    [Fact]
    public async Task Sin_serial_pasa_con_el_codigo_interno_de_la_empresa_nueva()
    {
        var equipo = await api.Datos.CrearEquipoAsync(await api.Datos.CrearEmpresaAsync(), ajustar: q => (q.Serial, q.CodigoInterno) = (null, "INT-ANTERIOR"));
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        (await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/traslados",
            Cuerpo((await api.Datos.CrearEmpresaAsync()).Id).Con("codigoInterno", " INT-NUEVO "), Http.Json)).EnsureSuccessStatusCode();

        Assert.Equal("INT-NUEVO", (await (await admin.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>()).CodigoInterno);
    }

    [Theory]
    [InlineData("otro traslado")]
    [InlineData("abrir un servicio")]
    public async Task Dos_a_la_vez_solo_gana_uno(string elOtro)
    {
        var origen = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(origen);
        var destino = await api.Datos.CrearEmpresaAsync();
        var tercera = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var version = (await (await admin.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>()).Version;
        Task<HttpResponseMessage> Trasladar(Empresa empresa) =>
            admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/traslados", Cuerpo(empresa.Id).Con("versionEquipo", version), Http.Json);
        api.Barrera.Armar(equipo.Id, participantes: 2);

        var respuestas = await Task.WhenAll(Trasladar(destino), elOtro == "otro traslado"
            ? Trasladar(tercera)
            : admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios", new { loQueBuscaCliente = "Revisar el equipo (prueba)" }, Http.Json));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], respuestas.Select(r => r.StatusCode).Order());
        await using var db = api.Datos.NuevoContexto();
        var eventos = await db.Eventos.Where(x => x.EquipoId == equipo.Id && x.Tipo != TipoEvento.Alta).Select(x => new { x.Tipo, x.EmpresaId }).ToListAsync();
        // Nunca un servicio abierto por la empresa anterior en un equipo que ya no es suyo.
        var empresaFinal = await db.Equipos.Where(q => q.Id == equipo.Id).Select(q => q.EmpresaId).SingleAsync();
        Assert.Equal(empresaFinal, Assert.Single(eventos).EmpresaId);
    }

    [Fact]
    public async Task Ninguna_fecha_cruza_el_traslado()
    {
        // Un trabajo hecho para la empresa anterior y anotado después quedaría a nombre de la nueva, que lo leería.
        var e = await PrepararAsync();
        await TrasladarAsync(e);
        var ruta = $"/api/equipos/{e.EquipoId}/servicios";
        object Servicio(DateTimeOffset? fecha) => new { loQueBuscaCliente = "Revisar el equipo (prueba)", fecha };
        var ayer = DateTimeOffset.UtcNow.AddDays(-1);

        var anterior = await e.Admin.PostAsJsonAsync(ruta, Servicio(ayer), Http.Json);
        Assert.Equal(HttpStatusCode.BadRequest, anterior.StatusCode);
        var nuevo = await (await e.Admin.PostAsJsonAsync(ruta, Servicio(null), Http.Json)).LeerAsync<ServicioDto>();

        Task<HttpResponseMessage> Corregir(Guid servicioId, string etapa, DateTimeOffset fecha) => e.Admin.PostAsJsonAsync(
            $"/api/equipos/{e.EquipoId}/correcciones",
            new { motivo = "La fecha estaba mal", etapa = new { servicioId, etapa, loQueBuscaCliente = "Revisar el equipo (prueba)", fecha } }, Http.Json);
        // Ni el servicio nuevo se corrige a antes, ni el viejo a después.
        Assert.Equal(HttpStatusCode.BadRequest, (await Corregir(nuevo.Id, "ingreso", ayer)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Corregir(e.ServicioId, "entrega", DateTimeOffset.UtcNow)).StatusCode);
        // Control: dentro de su periodo, sí.
        Assert.Equal(HttpStatusCode.Created, (await Corregir(e.ServicioId, "ingreso", DateTimeOffset.UtcNow.AddDays(-20))).StatusCode);
    }

    private static Dictionary<string, object?> Cuerpo(Guid empresaId) => new()
    {
        ["empresaId"] = empresaId,
        ["motivo"] = $"{Marca} Vendieron el equipo.",
        ["diagnostico"] = Diagnostico,
        ["ficha"] = Cuerpos.Ficha(),
    };

    private static async Task<TrasladoReservadoDto> TrasladarAsync(Escena e, Dictionary<string, object?>? cuerpo = null)
    {
        var respuesta = await e.Admin.PostAsJsonAsync($"/api/equipos/{e.EquipoId}/traslados", cuerpo ?? Cuerpo(e.Nueva.Id), Http.Json);
        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        return await respuesta.LeerAsync<TrasladoReservadoDto>();
    }

    private static async Task<string> PdfAsync(HttpClient http, string ruta) => Pdf.Texto(await http.GetByteArrayAsync(ruta));

    /// <summary>
    /// Pide todas las rutas GET que registra la API, cada una con todos los ids de la escena, y devuelve lo que respondieron: cuerpo
    /// (en un PDF, su texto) y cabeceras. Una ruta nueva entra sola.
    /// </summary>
    private async Task<List<(string Plantilla, string Ruta, HttpStatusCode Estado, string Texto)>> RecorrerAsync(HttpClient http, Escena e, Guid? trasladoId = null)
    {
        await using var db = api.Datos.NuevoContexto();
        var eventos = await db.Eventos.Where(x => x.EquipoId == e.EquipoId).Select(x => x.Id).ToListAsync();
        List<string> ids = [.. eventos.Append(e.EquipoId).Append(e.OtroEquipoId).Append(e.EvidenciaId).Append(trasladoId ?? Guid.Empty).Distinct().Select(id => id.ToString())];
        var plantillas = api.Fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(x => x.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("GET") == true)
            .Select(x => x.RoutePattern.RawText!.TrimStart('/')).Distinct().ToList();
        var respuestas = new List<(string, string, HttpStatusCode, string)>();
        foreach (var plantilla in plantillas)
        {
            var valores = !plantilla.Contains('{', StringComparison.Ordinal) ? [""]
                : plantilla.Contains("{codigo}", StringComparison.Ordinal) ? [e.Codigo, e.OtroCodigo] : ids;
            foreach (var valor in valores)
            {
                var ruta = "/" + System.Text.RegularExpressions.Regex.Replace(plantilla, @"\{[^}]+\}", valor) + "?tamano=100";
                using var respuesta = await http.GetAsync(ruta);
                var texto = new StringBuilder(await Pdf.TextoDeRespuestaAsync(respuesta)).Append('\n').Append(respuesta.Headers).Append(respuesta.Content.Headers);
                respuestas.Add((plantilla, ruta, respuesta.StatusCode, texto.ToString()));
            }
        }

        return respuestas;
    }

    private async Task<Escena> PrepararAsync()
    {
        var (anterior, nueva) = (await api.Datos.CrearEmpresaAsync(), await api.Datos.CrearEmpresaAsync());
        var (ana, bruno, ambas) = (await api.Datos.CrearUsuarioAsync(), await api.Datos.CrearUsuarioAsync(), await api.Datos.CrearUsuarioAsync());
        await api.Datos.AsignarAsync(ana, anterior);
        await api.Datos.AsignarAsync(bruno, nueva);
        await api.Datos.AsignarAsync(ambas, anterior, nueva);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        async Task<T> PostAsync<T>(HttpClient http, string ruta, object cuerpo) => await (await http.PostAsJsonAsync(ruta, cuerpo, Http.Json)).LeerAsync<T>();

        var otro = await api.Datos.CrearEquipoAsync(anterior);
        // Lo registra su cliente; el técnico lo confirma con la ficha, que abre el primer servicio.
        var equipo = await PostAsync<EquipoDto>(await api.ClienteComoAsync(ana), "/api/equipos",
            Cuerpos.EquipoDeCliente(anterior.Id).Con("queLePasa", $"QueLePasa{Marca} se apaga solo."));
        var ficha = Cuerpos.Ficha()
            .Con("usoPrincipal", "Uso" + Marca).Con("asignadoA", "Persona" + Marca).Con("antivirus", "Antivirus" + Marca).Con("licenciasAlDia", true)
            .Con("ubicacion", "Ubicacion" + Marca).Con("horarioUso", "Horario" + Marca).Con("softwarePrincipal", "Software" + Marca).Con("perifericos", "Perifericos" + Marca);
        (await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/confirmacion", new
        {
            loQueBuscaCliente = "Busca" + Marca,
            identificacion = new { tipo = "portatil", marca = "Lenovo", modelo = "ThinkPad T14", serial = equipo.Serial, codigoInterno = "Interno" + Marca },
            ficha,
        }, Http.Json)).EnsureSuccessStatusCode();

        // Un servicio que terminó hace días: sus fechas se corrigen, porque la confirmación lo abre ahora.
        await using var db = api.Datos.NuevoContexto();
        var servicioId = await db.Eventos.Where(x => x.EquipoId == equipo.Id && x.Tipo == TipoEvento.Servicio).Select(x => x.Id).SingleAsync();
        var etapas = $"/api/servicios/{servicioId}/etapas";
        await PostAsync<ServicioDto>(admin, etapas, new { diagnostico = new { diagnostico = "Diagnostico" + Marca, solucionPropuesta = "Solucion" + Marca, observacion = "Observa" + Marca } });
        await PostAsync<ServicioDto>(admin, etapas, new
        {
            tratamiento = new
            {
                loQueSeHizo = "Hecho" + Marca,
                motivo = "Motivo" + Marca,
                cambios = new object[]
                {
                    new { clase = "hardware", componente = "Pieza" + Marca, antes = "Antes" + Marca, despues = "Despues" + Marca, campoFicha = "ram_gb", valorFicha = "32", equipoOrigenId = otro.Id },
                    new { clase = "software", componente = "Programa" + Marca, despues = "Version" + Marca },
                },
            },
        });
        var evidencia = await (await admin.PostAsync($"/api/servicios/{servicioId}/evidencias",
            AdjuntosTests.Formulario("resultado_herramienta", Encoding.UTF8.GetBytes("Contenido" + Marca), "Evidencia" + Marca))).LeerAsync<EvidenciaDto>();
        await PostAsync<ServicioDto>(admin, etapas, new { entrega = new { observacion = "Entrega" + Marca } });
        (await admin.PostAsync($"/api/equipos/{equipo.Id}/foto", AdjuntosTests.Foto(motivo: "Foto" + Marca))).EnsureSuccessStatusCode();
        await PostAsync<EventoHistorialDto>(admin, $"/api/equipos/{equipo.Id}/correcciones", new
        {
            motivo = "Corrige" + Marca,
            equipo = new { ficha = ficha.Con("ramGb", 32).Con("asignadoA", "OtraPersona" + Marca) },
        });
        return new Escena(anterior, nueva, ana, bruno, ambas, admin, equipo.Id, equipo.CodigoQr, otro.Id, otro.CodigoQr, servicioId, evidencia.Id, equipo.Serial!);
    }

    private sealed record ListaDeEquipos(List<EquipoDto> Elementos, int Total);

    private sealed record ListaDeEventos(List<EventoHistorialDto> Elementos, int Total);
}
