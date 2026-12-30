using System.Net;
using System.Text;
using System.Text.Json;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Informes;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Informes en PDF (CU-11): el historial del equipo y la orden de servicio. El texto se extrae con PdfPig, como lo
/// haría un lector, para comprobar qué lleva y, sobre todo, qué no lleva: la parte interna (RNF-02), "asignado a" y
/// nombres de personas.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public class InformesTests(ApiFixture api)
{
    private sealed record Escenario(Empresa Empresa, Usuario Cliente, Equipo Equipo, HistorialDePrueba Historial);

    /// <summary>Un cliente con un equipo de historial completo y la parte interna con centinelas en cada evento.</summary>
    private async Task<Escenario> CrearEscenarioAsync()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var historial = await api.Datos.CrearHistorialCompletoAsync(equipo);
        foreach (var eventoId in new[] { equipo.Eventos.Single().Id, historial.Servicio.Id, historial.Cambio.Id, historial.Correccion.Id })
        {
            await api.Datos.AgregarParteInternaAsync(eventoId, $"CENTINELA-INTERNO-{Guid.NewGuid():N}", RecorridoDeRutasTests.PrecioCentinela,
                RecorridoDeRutasTests.MinutosCentinela, $"CENTINELA-MOTIVO-{Guid.NewGuid():N}");
        }

        return new Escenario(empresa, cliente, equipo, historial);
    }

    /// <summary>Las fugas de la parte interna en el texto, también con el precio escrito con separadores de miles.</summary>
    private static List<string> Fugas(string texto) =>
        [.. RecorridoDeRutasTests.Fugas(texto).Concat(RecorridoDeRutasTests.Fugas(texto.Replace(".", "", StringComparison.Ordinal)
            .Replace(",", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal))).Distinct()];

    [Theory]
    [InlineData(Rol.Cliente)]
    [InlineData(Rol.Admin)]
    public async Task El_historial_en_pdf_trae_la_ficha_y_la_linea_de_vida_sin_la_parte_interna(Rol rol)
    {
        var e = await CrearEscenarioAsync();
        var http = await api.ClienteComoAsync(rol == Rol.Admin ? api.Datos.Admin : e.Cliente);

        var respuesta = await http.GetAsync($"/api/equipos/{e.Equipo.Id}/historial.pdf");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("application/pdf", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Equal($"historial-{e.Equipo.CodigoQr}.pdf", respuesta.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal("attachment", respuesta.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("nosniff", respuesta.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("default-src 'none'; sandbox", respuesta.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);

        var pdf = await respuesta.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-"u8.ToArray(), pdf[..5]);
        var texto = Pdf.Texto(pdf);
        var numero = await NumeroOrdenAsync(e.Historial.Servicio.Id);
        foreach (var esperado in new[]
        {
            "Historial del equipo", e.Equipo.CodigoQr, e.Empresa.Nombre, "Marca de prueba", e.Equipo.Serial!, "Ficha técnica",
            "Procesador de prueba", "8 GB", "256 GB SSD", "Datos del equipo", "Línea de vida", "Alta", $"Servicio N.º {numero}", "ENTREGADO",
            "Lo que busca el cliente Lo que busca el cliente (prueba)", "Ingreso", "Se corrigió después: la corrección, con su motivo",
            "Después", "Solución de prueba", "Tratamiento", "Lo que se hizo (prueba)", "Entrega", "Cambio de componente",
            $"Memoria RAM (hardware), en el servicio N.º {numero}.", "16 GB", "Corrección", "Motivo de prueba", $"Qué corrige Diagnóstico del servicio N.º {numero}",
            "Evidencia de prueba", $"/equipos/{e.Equipo.CodigoQr}", "Página 1 de", "Generado con Vitae Tech el",
            // Quién atiende el equipo, con los mismos datos que la orden.
            ApiFixture.Tecnico.NombreComercial, $"Teléfono: {ApiFixture.Tecnico.Telefono}. Correo: {ApiFixture.Tecnico.Correo}",
            $"NIT/RUT: {ApiFixture.Tecnico.Nit}",
            $"Resumen Servicios realizados 1 Último servicio N.º {numero}, entregado el",
        })
        {
            Assert.Contains(esperado, texto, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Servicio en curso", texto, StringComparison.Ordinal);
        // El QR lleva a la ficha y su enlace, partido o no, está escrito debajo.
        var url = $"{ApiFixture.UrlFrontend}/equipos/{e.Equipo.CodigoQr}";
        var (leido, caja) = Pdf.Qr(pdf);
        Assert.Equal(url, leido);
        var primera = Pdf.PalabrasDeLaPrimera(pdf);
        Assert.Contains(url, string.Concat(primera.Where(p => p.Caja.Top < caja.Bottom && p.Caja.Right > caja.Left && p.Caja.Top > caja.Bottom - 45).Select(p => p.Texto)),
            StringComparison.Ordinal);
        // Del más antiguo al más reciente.
        var orden = new[] { "Lo que busca el cliente", "Cambio de componente", "Qué corrige" }.Select(t => texto.IndexOf(t, StringComparison.Ordinal)).ToList();
        Assert.Equal(orden.Order(), orden);

        Assert.Empty(Fugas(texto));
        // La primera versión interna del servicio no lleva centinela: se busca por su texto.
        Assert.DoesNotContain(e.Historial.Interno.Notas!, texto, StringComparison.Ordinal);
        // "Asignado a" (vigente y corregido) y los nombres de las personas no van en un documento que circula.
        foreach (var personal in new[] { "Área de pruebas", "Área A", "Área B", e.Cliente.Nombre, api.Datos.Admin.Nombre, e.Cliente.Correo })
        {
            Assert.DoesNotContain(personal, texto, StringComparison.Ordinal);
        }

        Assert.Equal(($"Historial del equipo {e.Equipo.CodigoQr}", "Vitae Tech"), (Pdf.Metadatos(pdf).Titulo, Pdf.Metadatos(pdf).Autor));
    }

    [Theory]
    [InlineData(EstadoEquipo.Pendiente, HttpStatusCode.Conflict)]
    [InlineData(EstadoEquipo.Rechazado, HttpStatusCode.Conflict)]
    [InlineData(EstadoEquipo.Activo, HttpStatusCode.OK)]
    [InlineData(EstadoEquipo.DeBaja, HttpStatusCode.OK)]
    public async Task Un_equipo_sin_confirmar_no_tiene_pdf_y_uno_de_baja_lo_conserva(EstadoEquipo estado, HttpStatusCode esperado)
    {
        var equipo = await api.Datos.CrearEquipoAsync(await api.Datos.CrearEmpresaAsync(), estado);
        var http = await api.ClienteComoAsync(api.Datos.Admin);

        Assert.Equal(esperado, (await http.GetAsync($"/api/equipos/{equipo.Id}/historial.pdf")).StatusCode);
    }

    [Fact]
    public void El_detector_encuentra_un_centinela_dentro_de_un_pdf()
    {
        // Control: si el centinela llegara al documento, la extracción con PdfPig lo vería (también partido en líneas).
        var equipo = new EquipoDto(Guid.NewGuid(), Guid.NewGuid(), "Empresa", "VT-CONTROL1", TipoEquipo.Portatil, "CENTINELA-MARCA",
            "Modelo", "Serial", null, EstadoEquipo.Activo, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, false, 1);
        var pdf = PdfHistorial.Generar(equipo, [], "https://app.vitae.test/equipos/VT-CONTROL1", ApiFixture.Tecnico, DateTimeOffset.UtcNow);

        Assert.Contains("notas o motivo centinela", Fugas(Pdf.Texto(pdf)));
    }

    private static readonly DateTimeOffset _hora = new(2026, 3, 14, 15, 30, 0, TimeSpan.Zero);

    private static EquipoDto EquipoDePrueba(string empresa = "Empresa de prueba", string modelo = "Modelo") =>
        new(Guid.NewGuid(), Guid.NewGuid(), empresa, "VT-CONTROL1", TipoEquipo.Portatil, "Marca", modelo, "Serial", null, EstadoEquipo.Activo,
            _hora, _hora, null, false, 1);

    [Fact]
    public async Task El_resumen_dice_cuantos_servicios_hubo_el_ultimo_entregado_y_la_etapa_del_que_esta_en_curso()
    {
        var equipo = await api.Datos.CrearEquipoAsync(await api.Datos.CrearEmpresaAsync());
        var http = await api.ClienteComoAsync(api.Datos.Admin);
        async Task<string> TextoAsync() => Pdf.Texto(await (await http.GetAsync($"/api/equipos/{equipo.Id}/historial.pdf")).Content.ReadAsByteArrayAsync());

        Assert.Contains("Servicios realizados 0 Último servicio Sin servicios todavía Datos del equipo", await TextoAsync(), StringComparison.Ordinal);

        await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega, _hora.AddDays(-30));
        var ultimo = await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega, _hora);
        var enCurso = await api.Datos.CrearServicioAsync(equipo, Etapa.Diagnostico, _hora.AddDays(10));

        Assert.Contains($"Servicios realizados 2 Último servicio N.º {await NumeroOrdenAsync(ultimo.Id)}, entregado el 14 de marzo de 2026 "
            + $"Servicio en curso N.º {await NumeroOrdenAsync(enCurso.Id)}, desde el 24 de marzo de 2026, en Diagnóstico Datos del equipo", await TextoAsync(), StringComparison.Ordinal);
    }

    /// <summary>Los mismos códigos difíciles de la etiqueta (<see cref="EtiquetaTests"/>), en el QR del PDF.</summary>
    [Theory]
    [InlineData("VT-SU57466E")]
    [InlineData("QR-01F713D47ED4")]
    public void Un_qr_dificil_de_encontrar_tambien_se_lee_en_el_pdf(string codigo)
    {
        var url = $"{ApiFixture.UrlFrontend}/equipos/{codigo}";

        Assert.Equal(url, Pdf.Qr(PdfHistorial.Generar(EquipoDePrueba(), [], url, ApiFixture.Tecnico, _hora)).Texto);
    }

    [Theory]
    [InlineData("http://localhost:5173")]
    [InlineData("https://un-dominio-bastante-largo-para-el-inventario.ejemplo.com.co")]
    public void Con_nombres_largos_nada_se_monta_sobre_el_qr(string origen)
    {
        var tecnico = new OpcionesTecnico
        {
            NombreComercial = string.Concat(Enumerable.Repeat("Servicio Largo ", 6)),
            Telefono = "601 555 0100",
            Correo = $"{new string('c', 60)}@pruebas.test",
        };
        var url = $"{origen}/equipos/VT-CONTROL1";
        var pdf = PdfHistorial.Generar(EquipoDePrueba(new string('E', 120), string.Concat(Enumerable.Repeat("modelo largo ", 10))), [], url, tecnico, _hora);

        var (leido, caja) = Pdf.Qr(pdf);
        Assert.Equal(url, leido);
        // La zona silenciosa: cuatro módulos en blanco. Un QR de este tamaño tiene 33 módulos o más.
        var margen = caja.Width / 33 * 4;
        Assert.Empty(Pdf.PalabrasDeLaPrimera(pdf).Where(p => p.Caja.Right > caja.Left - margen && p.Caja.Top > caja.Bottom - margen).Select(p => p.Texto));
    }

    [Fact]
    public void El_historial_empieza_con_la_marca_y_pone_los_datos_cortos_en_dos_columnas()
    {
        var largo = string.Concat(Enumerable.Repeat("Programa ", 30));
        var ficha = new FichaTecnicaDto("CPU", 8, TipoAlmacenamiento.Ssd, 512, "SO", "11", "Oficina", "Área de pruebas", null, null, null,
            null, null, null, null, null, largo, "Antivirus", null, "Recepción", null);
        var palabras = Pdf.PalabrasDeLaPrimera(PdfHistorial.Generar(EquipoDePrueba() with { Ficha = ficha }, [], "https://app.vitae.test/equipos/VT-CONTROL1",
            ApiFixture.Tecnico, _hora)).ToList();
        UglyToad.PdfPig.Core.PdfRectangle Caja(string texto) => palabras.First(p => p.Texto == texto).Caja;

        // Lo primero que se lee, arriba a la izquierda.
        Assert.Equal(["VT", "Vitae", "Tech"], palabras.OrderByDescending(p => Math.Round(p.Caja.Centroid.Y / 6)).ThenBy(p => p.Caja.Left).Take(3).Select(p => p.Texto));
        // Dos datos en cada renglón, y la segunda columna empieza siempre en el mismo sitio.
        foreach (var (izquierda, derecha) in new[] { ("Código", "Estado"), ("Procesador", "RAM"), ("Almacenamiento", "Sistema") })
        {
            Assert.InRange(Math.Abs(Caja(izquierda).Bottom - Caja(derecha).Bottom), 0, 3);
            Assert.InRange(Caja(derecha).Left, 315, 317);
        }

        // Un texto largo toma el ancho completo: no queda apretado en media hoja.
        Assert.True(palabras.Where(p => p.Texto == "Programa").Max(p => p.Caja.Right) > 500);
    }

    private static EventoHistorialDto Correccion(string campo, string antes, string ahora) =>
        new(Guid.NewGuid(), TipoEvento.Correccion, _hora, Guid.NewGuid(), "Autor", Rol.Admin, null, null, null, null, new CorreccionDto(
            ObjetivoCorreccion.Evento, null, "Motivo de la corrección.",
            JsonSerializer.SerializeToElement(new Dictionary<string, string> { ["etapa"] = "diagnostico", [campo] = antes }),
            JsonSerializer.SerializeToElement(new Dictionary<string, string> { ["etapa"] = "diagnostico", [campo] = ahora }), []));

    [Fact]
    public void Una_correccion_marca_solo_las_palabras_que_cambiaron_sin_depender_del_color()
    {
        var pdf = PdfHistorial.Generar(EquipoDePrueba(),
            [Correccion("diagnostico", "Solo tiene 4 GB de RAM y se congela.", "Solo tiene 8 GB de RAM y se congela mucho.")],
            "https://app.vitae.test/equipos/VT-CONTROL1", ApiFixture.Tecnico, _hora);

        var (tachadas, subrayadas) = Pdf.Marcadas(pdf);
        Assert.Equal(["4", "congela."], tachadas);
        Assert.Equal(["8", "congela", "mucho."], subrayadas);
        var texto = Pdf.Texto(pdf);
        Assert.Contains("Antes: Solo tiene 4 GB de RAM y se congela.", texto, StringComparison.Ordinal);
        Assert.Contains("Ahora: Solo tiene 8 GB de RAM y se congela mucho.", texto, StringComparison.Ordinal);
        Assert.Contains("Tachado, lo que se quitó. En negrita y subrayado, lo que se agregó.", texto, StringComparison.Ordinal);
    }

    [Fact]
    public void El_tachado_no_se_come_los_espacios()
    {
        var pdf = PdfHistorial.Generar(EquipoDePrueba(), [Correccion("diagnostico", "Solo tiene 4 GB de RAM.", "Solo tiene 8 GB de RAM.")],
            "https://app.vitae.test/equipos/VT-CONTROL1", ApiFixture.Tecnico, _hora);

        // A cada lado de la raya queda al menos lo que mide un espacio entre dos palabras sin marca.
        var (antes, despues, normal) = Pdf.AireDelTachado(pdf, "tiene", "GB", "Solo");
        Assert.InRange(antes, normal * 0.9, normal * 2);
        Assert.InRange(despues, normal * 0.9, normal * 2);
    }

    private static EventoHistorialDto ServicioLargo(int renglones)
    {
        EtapaDto Etapa(Etapa etapa, string? diagnostico = null, string? hecho = null) =>
            new(etapa, _hora, Guid.NewGuid(), "Autor", diagnostico, null, hecho, null, null);
        var largo = string.Join('\n', Enumerable.Range(1, renglones).Select(i => $"renglon{i:000}"));
        return new(Guid.NewGuid(), TipoEvento.Servicio, _hora, Guid.NewGuid(), "Autor", Rol.Admin, null, null, new ServicioDto(
            Guid.NewGuid(), Guid.NewGuid(), 27, _hora, Guid.NewGuid(), "Autor", "No enciende.", Dominio.Etapa.Tratamiento, false,
            [Etapa(Dominio.Etapa.Ingreso), Etapa(Dominio.Etapa.Diagnostico, "La fuente falla."), Etapa(Dominio.Etapa.Tratamiento, hecho: largo)], [], []), null, null);
    }

    [Fact]
    public void Un_servicio_partido_entre_paginas_dice_de_cual_es_la_continuacion()
    {
        var baja = new EventoHistorialDto(Guid.NewGuid(), TipoEvento.Baja, _hora, Guid.NewGuid(), "Autor", Rol.Admin, "Fin.", null, null, null, null);
        var varias = 0;
        // Con cada largo el corte cae en un sitio distinto, también justo al terminar el servicio.
        foreach (var renglones in Enumerable.Range(1, 110))
        {
            var paginas = Pdf.Paginas(PdfHistorial.Generar(EquipoDePrueba(), [ServicioLargo(renglones), baja], "https://app.vitae.test/equipos/VT-CONTROL1",
                ApiFixture.Tecnico, _hora));
            // La lleva toda página que sigue con el servicio, y ninguna otra.
            foreach (var pagina in paginas.Skip(1))
            {
                var primero = pagina.IndexOf("renglon", StringComparison.Ordinal);
                var titulo = pagina.IndexOf("ENTREGADO", StringComparison.Ordinal) + pagina.IndexOf("EN CURSO", StringComparison.Ordinal);
                var sigue = primero >= 0 && titulo < 0;
                // El número va en otra letra y el lector lo saca después de la frase.
                Assert.Equal(sigue, pagina.Contains(", continuación", StringComparison.Ordinal) && pagina.Contains("000027", StringComparison.Ordinal));
                Assert.Equal(sigue, pagina.Contains("continuación", StringComparison.Ordinal));
                varias += sigue ? 1 : 0;
            }

            Assert.Equal(renglones, paginas.Sum(p => p.Split("renglon").Length - 1));
        }

        Assert.True(varias > 50);
    }

    [Fact]
    public void Diagnostico_sale_una_sola_vez_como_titulo_de_su_etapa()
    {
        var evento = ServicioLargo(1);
        var historial = Pdf.Texto(PdfHistorial.Generar(EquipoDePrueba(), [evento], "https://app.vitae.test/equipos/VT-CONTROL1", ApiFixture.Tecnico, _hora));
        Assert.DoesNotContain("Diagnóstico Diagnóstico", historial, StringComparison.Ordinal);
        Assert.Matches("Diagnóstico [^.]{0,60}La fuente falla\\.", historial);
        Assert.Equal(1, historial.Split("Diagnóstico").Length - 1);
    }

    [Fact]
    public void Ninguna_pagina_termina_en_un_titulo_o_en_una_regla_sin_su_evento()
    {
        // Con cada cantidad de eventos, el corte de página cae en un sitio distinto.
        var eventos = Enumerable.Range(0, 40).Select(i => new EventoHistorialDto(Guid.NewGuid(), TipoEvento.Baja, _hora.AddDays(i), Guid.NewGuid(),
            "Autor", Rol.Admin, string.Concat(Enumerable.Repeat("motivo largo ", i * 3)) + "fin.", null, null, null, null)).ToList();
        for (var lineasDelModelo = 0; lineasDelModelo < 24; lineasDelModelo++)
        {
            var equipo = EquipoDePrueba(modelo: string.Concat(Enumerable.Repeat("modelo largo de prueba para mover el corte ", lineasDelModelo)));
            var pdf = PdfHistorial.Generar(equipo, eventos, "https://app.vitae.test/equipos/VT-CONTROL1", ApiFixture.Tecnico, _hora);
            Assert.All(Pdf.Paginas(pdf), p =>
            {
                var contenido = p[..p.IndexOf("Fechas y horas en hora de Colombia", StringComparison.Ordinal)].TrimEnd();
                Assert.False(contenido.EndsWith("del más antiguo al más reciente.", StringComparison.Ordinal) || contenido.EndsWith("Baja", StringComparison.Ordinal), contenido);
            });
            Assert.Empty(Pdf.ReglasSolasAlPie(pdf));
        }
    }

    [Fact]
    public void Si_cambio_casi_todo_van_los_dos_textos_sin_marcas_ni_explicacion()
    {
        var pdf = PdfHistorial.Generar(EquipoDePrueba(), [Correccion("diagnostico", "La batería está agotada.", "Falla el cargador original")],
            "https://app.vitae.test/equipos/VT-CONTROL1", ApiFixture.Tecnico, _hora);

        var (tachadas, subrayadas) = Pdf.Marcadas(pdf);
        Assert.Empty(tachadas);
        Assert.Empty(subrayadas);
        Assert.DoesNotContain("Tachado", Pdf.Texto(pdf), StringComparison.Ordinal);
    }

    [Fact]
    public void Una_correccion_de_textos_largos_pasa_de_pagina_sin_perder_palabras()
    {
        var antes = Largo("texto");
        var pdf = PdfHistorial.Generar(EquipoDePrueba(), [Correccion("diagnostico", antes, antes.Replace("texto0200", "cambiado", StringComparison.Ordinal))],
            "https://app.vitae.test/equipos/VT-CONTROL1", ApiFixture.Tecnico, _hora);

        // Lo que se dibuja fuera de la hoja también se extrae: se mira que cada palabra caiga dentro del área del contenido.
        Assert.Equal(antes.Split(' ').Length * 2 - 1, Pdf.PalabrasDentroDeLaHoja(pdf).Count(p => p.StartsWith("texto0", StringComparison.Ordinal)));
        var (tachadas, subrayadas) = Pdf.Marcadas(pdf);
        Assert.Equal(["texto0200"], tachadas);
        Assert.Equal(["cambiado"], subrayadas);
    }

    [Fact]
    public async Task Un_pdf_de_otra_empresa_o_inexistente_responde_404_y_sin_sesion_401()
    {
        var e = await CrearEscenarioAsync();
        var otro = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(otro, await api.Datos.CrearEmpresaAsync());
        var http = await api.ClienteComoAsync(otro);

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/equipos/{e.Equipo.Id}/historial.pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/servicios/{e.Historial.Servicio.Id}/orden.pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/equipos/{Guid.NewGuid()}/historial.pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/servicios/{Guid.NewGuid()}/orden.pdf")).StatusCode);

        var anonimo = api.ClienteAnonimo();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"/api/equipos/{e.Equipo.Id}/historial.pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync($"/api/servicios/{e.Historial.Servicio.Id}/orden.pdf")).StatusCode);
    }

    [Fact]
    public async Task La_orden_trae_por_defecto_solo_la_copia_del_cliente()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        // Hora fija para comprobar la hora de Colombia: 15:30 UTC son las 10:30 en Bogotá.
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Diagnostico, new DateTimeOffset(2026, 3, 14, 15, 30, 0, TimeSpan.Zero));
        await api.Datos.AgregarParteInternaAsync(servicio.Id, "CENTINELA-INTERNO-orden", RecorridoDeRutasTests.PrecioCentinela,
            RecorridoDeRutasTests.MinutosCentinela);
        var http = await api.ClienteComoAsync(cliente);

        var respuesta = await http.GetAsync($"/api/servicios/{servicio.Id}/orden.pdf");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var numero = await NumeroOrdenAsync(servicio.Id);
        Assert.Equal($"orden-{numero}.pdf", respuesta.Content.Headers.ContentDisposition?.FileName);
        var pdf = await respuesta.Content.ReadAsByteArrayAsync();
        var paginas = Pdf.Paginas(pdf);
        var pagina = Assert.Single(paginas);
        foreach (var esperado in new[]
        {
            "Orden de servicio", "N.º", numero, "Copia: cliente", "EN CURSO", "Etapa: Diagnóstico",
            "Ingresó el 14 de marzo de 2026, 10:30", "Cliente y equipo", empresa.Nombre, equipo.CodigoQr, "Lo que busca el cliente (prueba)",
            "Diagnóstico de prueba", "Solución de prueba", "Etapas pendientes: Tratamiento y Entrega", "Firma y nombre del cliente",
            "Firma y nombre del técnico", "Página 1 de 1",
            // Las dos partes: el técnico, con sus datos configurados en App:Tecnico, y la empresa cliente.
            ApiFixture.Tecnico.NombreComercial, $"Teléfono: {ApiFixture.Tecnico.Telefono}. Correo: {ApiFixture.Tecnico.Correo}",
            $"NIT/RUT: {ApiFixture.Tecnico.Nit}", $"Cliente {empresa.Nombre}",
        })
        {
            Assert.Contains(esperado, pagina, StringComparison.Ordinal);
        }

        // El título de la etapa y el texto de ejemplo, que empieza igual. Una vez más sería la etiqueta repetida.
        Assert.DoesNotContain("Diagnóstico Diagnóstico Diagnóstico", pagina, StringComparison.Ordinal);

        // Las personas siguen fuera: ni quien registró las etapas ni el cliente que descarga, ni "asignado a".
        foreach (var persona in new[] { api.Datos.Admin.Nombre, cliente.Nombre, cliente.Correo, "Área de pruebas" })
        {
            Assert.DoesNotContain(persona, pagina, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Copia: técnico", pagina, StringComparison.Ordinal);
        Assert.DoesNotContain("ENTREGADO", pagina, StringComparison.Ordinal);
        Assert.Empty(Fugas(pagina));
        Assert.Equal($"Orden de servicio N.º {numero}", Pdf.Metadatos(pdf).Titulo);
    }

    [Fact]
    public async Task Con_copias_todas_trae_cliente_tecnico_y_archivo_cada_una_en_su_pagina()
    {
        var e = await CrearEscenarioAsync();
        var http = await api.ClienteComoAsync(e.Cliente);

        var respuesta = await http.GetAsync($"/api/servicios/{e.Historial.Servicio.Id}/orden.pdf?copias=todas");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var numero = await NumeroOrdenAsync(e.Historial.Servicio.Id);
        Assert.Equal($"orden-{numero}-tres-copias.pdf", respuesta.Content.Headers.ContentDisposition?.FileName);
        var paginas = Pdf.Paginas(await respuesta.Content.ReadAsByteArrayAsync());
        Assert.Equal(3, paginas.Count);
        foreach (var (pagina, copia) in paginas.Zip(new[] { "cliente", "técnico", "archivo" }))
        {
            Assert.Contains($"Copia: {copia}", pagina, StringComparison.Ordinal);
            Assert.Contains("ENTREGADO", pagina, StringComparison.Ordinal);
            Assert.DoesNotContain("EN CURSO", pagina, StringComparison.Ordinal);
            // La orden lleva los cambios dentro del Tratamiento y la versión vigente de la etapa corregida.
            Assert.Contains("Memoria RAM (hardware)", pagina, StringComparison.Ordinal);
            Assert.Contains("Se corrigió después: la corrección, con su motivo", pagina, StringComparison.Ordinal);
            Assert.Empty(Fugas(pagina));
        }
    }

    [Fact]
    public async Task La_orden_de_una_persona_natural_lleva_su_nombre_como_cliente_en_cada_copia()
    {
        // Es la otra parte del documento y lo firma: su nombre va aunque sea el de una persona.
        var persona = new Empresa { Nombre = $"Persona Natural {Guid.NewGuid():N}"[..28], Tipo = TipoEmpresa.PersonaNatural, Contacto = "persona@pruebas.test" };
        await using (var db = api.Datos.NuevoContexto())
        {
            db.Empresas.Add(persona);
            await db.SaveChangesAsync();
        }

        var equipo = await api.Datos.CrearEquipoAsync(persona);
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega);
        await api.Datos.AgregarParteInternaAsync(servicio.Id, "CENTINELA-INTERNO-persona", RecorridoDeRutasTests.PrecioCentinela,
            RecorridoDeRutasTests.MinutosCentinela);
        var http = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await http.GetAsync($"/api/servicios/{servicio.Id}/orden.pdf?copias=todas");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        foreach (var pagina in Pdf.Paginas(await respuesta.Content.ReadAsByteArrayAsync()))
        {
            Assert.Contains($"Cliente {persona.Nombre}", pagina, StringComparison.Ordinal);
            Assert.Contains(ApiFixture.Tecnico.NombreComercial, pagina, StringComparison.Ordinal);
            Assert.DoesNotContain(api.Datos.Admin.Nombre, pagina, StringComparison.Ordinal);
            Assert.Empty(Fugas(pagina));
        }
    }

    [Theory]
    [InlineData("tres")]
    [InlineData("tecnico")]
    [InlineData("1")]
    public async Task Un_valor_de_copias_desconocido_responde_400(string copias)
    {
        var e = await CrearEscenarioAsync();
        var http = await api.ClienteComoAsync(e.Cliente);

        var respuesta = await http.GetAsync($"/api/servicios/{e.Historial.Servicio.Id}/orden.pdf?copias={copias}");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("todas", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_textos_largos_pasan_a_otra_pagina_sin_perder_nada()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var servicio = api.Datos.NuevoServicio(equipo, Etapa.Entrega, DateTimeOffset.UtcNow.AddHours(-5));
        // Cada campo con 4000 caracteres (el máximo), palabras numeradas para encontrar la primera y la última. Además:
        // un emoji y un ideograma que las fuentes no tienen, un espacio de ancho cero y una palabra más ancha que la hoja.
        servicio.Servicio.LoQueBuscaCliente = Largo("busca");
        foreach (var etapa in servicio.Servicio.Etapas)
        {
            etapa.Observacion = Largo($"obs{(int)etapa.Etapa}");
        }

        var diagnostico = servicio.Servicio.Etapas.Single(x => x.Etapa == Etapa.Diagnostico);
        diagnostico.Diagnostico = "Rinde mal 🔥 y muestra 漢字\u200Bjunto. " + new string('x', 300) + " fin-del-diagnostico";
        await using (var db = api.Datos.NuevoContexto())
        {
            db.Eventos.Add(servicio);
            await db.SaveChangesAsync();
        }

        var http = await api.ClienteComoAsync(api.Datos.Admin);
        foreach (var ruta in new[] { $"/api/servicios/{servicio.Id}/orden.pdf", $"/api/equipos/{equipo.Id}/historial.pdf" })
        {
            var respuesta = await http.GetAsync(ruta);
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            var paginas = Pdf.Paginas(await respuesta.Content.ReadAsByteArrayAsync());
            Assert.True(paginas.Count > 2, $"{ruta}: se esperaban varias páginas y hay {paginas.Count}");
            for (var i = 0; i < paginas.Count; i++)
            {
                Assert.Contains($"Página {i + 1} de {paginas.Count}", paginas[i], StringComparison.Ordinal);
            }

            var texto = string.Join(" ", paginas);
            foreach (var palabra in new[] { "busca0001", "busca0350", "obs00001", "obs00350", "obs30350", "Rinde mal ? y muestra ??junto", "fin-del-diagnostico" })
            {
                Assert.Contains(palabra, texto, StringComparison.Ordinal);
            }

            // La palabra de 300 "x" se parte en líneas, pero no se pierde ninguna letra.
            Assert.Equal(300, texto.Split(' ').Where(p => p.Length > 0 && p.All(c => c == 'x')).Sum(p => p.Length));
        }
    }

    /// <summary>Unas 4000 letras: "prefijo0001 prefijo0002 …".</summary>
    private static string Largo(string prefijo)
    {
        var texto = new StringBuilder();
        for (var i = 1; texto.Length + prefijo.Length + 5 <= 4000; i++)
        {
            texto.Append(prefijo).Append(i.ToString("D4", System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
        }

        return texto.ToString().TrimEnd();
    }

    private async Task<string> NumeroOrdenAsync(Guid servicioId)
    {
        await using var db = api.Datos.NuevoContexto();
        var numero = db.Servicios.Where(s => s.EventoId == servicioId).Select(s => s.NumeroOrden).Single();
        return TextosPdf.NumeroOrden(numero);
    }
}
