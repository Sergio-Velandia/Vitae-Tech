using System.Net;
using System.Text;
using VitaeTech.Api.Dominio;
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
            "Procesador de prueba", "8 GB", "256 GB, SSD", "Línea de vida", "Alta", $"Servicio N.º {numero}", "ENTREGADO",
            "Lo que buscaba el cliente", "Lo que busca el cliente (prueba)", "Etapa: Ingreso", "Etapa: Diagnóstico (corregida)",
            "Después", "Solución de prueba", "Etapa: Tratamiento", "Lo que se hizo (prueba)", "Etapa: Entrega", "Cambio de hardware",
            "Memoria RAM", "16 GB", "Corrección", "Motivo de prueba", $"Corrige el servicio N.º {numero}, etapa Diagnóstico",
            "Evidencia de prueba", $"{ApiFixture.UrlFrontend}/equipos/{e.Equipo.CodigoQr}", "Página 1 de",
        })
        {
            Assert.Contains(esperado, texto, StringComparison.Ordinal);
        }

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
            "Modelo", "Serial", null, EstadoEquipo.Activo, Guid.NewGuid(), DateTimeOffset.UtcNow, null, false);
        var pdf = PdfHistorial.Generar(equipo, [], "https://app.vitae.test/equipos/VT-CONTROL1", DateTimeOffset.UtcNow);

        Assert.Contains("notas o motivo centinela", Fugas(Pdf.Texto(pdf)));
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
            "Orden de servicio", $"N.º {numero}", "Copia: cliente", "EN REVISIÓN", "Etapa: Diagnóstico",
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
            Assert.DoesNotContain("EN REVISIÓN", pagina, StringComparison.Ordinal);
            // La orden lleva los cambios dentro del Tratamiento y la versión vigente de la etapa corregida.
            Assert.Contains("Memoria RAM (hardware)", pagina, StringComparison.Ordinal);
            Assert.Contains("Diagnóstico (corregida)", pagina, StringComparison.Ordinal);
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
        var servicio = api.Datos.NuevoServicio(equipo.Id, Etapa.Entrega, DateTimeOffset.UtcNow.AddHours(-5));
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
