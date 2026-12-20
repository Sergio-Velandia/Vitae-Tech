using System.Net;
using System.Net.Http.Json;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Criterio de salida de la Fase 3, de punta a punta y solo por HTTP: un equipo con cinco eventos (alta, servicio, cambio
/// de componente, corrección y baja) que el cliente lee en orden y sin ningún campo de la parte interna.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public class CriterioDeSalidaTests(ApiFixture api)
{
    [Fact]
    public async Task El_cliente_lee_los_cinco_eventos_en_orden_y_sin_la_parte_interna()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var http = await api.ClienteComoAsync(cliente);

        // 1. Alta por el admin, que abre el servicio en Ingreso.
        var equipo = await (await admin.PostAsJsonAsync("/api/equipos",
            Cuerpos.Equipo(empresa.Id).Con("loQueBuscaCliente", "El equipo se apaga solo al abrir la contabilidad."), Http.Json))
            .LeerAsync<EquipoDto>();
        var historial = $"/api/equipos/{equipo.Id}/historial?tamano=100";
        var servicioId = (await (await admin.GetAsync(historial)).LeerElementosAsync<EventoHistorialDto>())
            .Single(e => e.Tipo == TipoEvento.Servicio).Id;
        var etapas = $"/api/servicios/{servicioId}/etapas";

        // 2. Diagnóstico, Tratamiento con un cambio de componente, evidencia y Entrega.
        await Exito(await admin.PostAsJsonAsync(etapas, new
        {
            diagnostico = new { diagnostico = "Ventilador obstruido y pasta térmica seca.", solucionPropuesta = "Limpiar y cambiar la pasta térmica." },
        }, Http.Json));
        await Exito(await admin.PostAsJsonAsync(etapas, new
        {
            tratamiento = new
            {
                loQueSeHizo = "Limpieza interna, pasta térmica nueva y ampliación de memoria.",
                motivo = "El equipo se recalentaba y se quedaba sin memoria.",
                cambios = new[] { new { clase = "hardware", componente = "Memoria RAM", antes = "8 GB", despues = "16 GB", campoFicha = "ram_gb", valorFicha = "16" } },
            },
        }, Http.Json));
        await Exito(await admin.PostAsync($"/api/servicios/{servicioId}/evidencias",
            AdjuntosTests.Formulario("resultado_herramienta", "Temperatura en reposo: 41 °C."u8.ToArray(), "Prueba de temperatura.")));
        await Exito(await admin.PostAsJsonAsync(etapas, new { entrega = new { observacion = "Se entregó funcionando." } }, Http.Json));

        // 3. Corrección del diagnóstico, con motivo.
        await Exito(await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/correcciones", new
        {
            motivo = "El diagnóstico omitía el polvo en el disipador.",
            etapa = new
            {
                servicioId,
                etapa = "diagnostico",
                diagnostico = "Ventilador y disipador obstruidos; pasta térmica seca.",
                solucionPropuesta = "Limpiar y cambiar la pasta térmica.",
            },
        }, Http.Json));

        // 4. Baja.
        await Exito(await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/baja", new { motivo = "Se reemplazó por un equipo nuevo." }, Http.Json));

        // 5. Parte interna con centinelas en cada evento, dos versiones por evento.
        var eventos = await (await admin.GetAsync(historial)).LeerElementosAsync<EventoHistorialDto>();
        foreach (var evento in eventos)
        {
            for (var version = 1; version <= 2; version++)
            {
                await Exito(await admin.PostAsJsonAsync($"/api/eventos/{evento.Id}/interno", new
                {
                    versionActual = version == 1 ? (int?)null : 1,
                    notas = $"CENTINELA-NOTA-{version}",
                    precio = RecorridoDeRutasTests.PrecioCentinela,
                    minutos = RecorridoDeRutasTests.MinutosCentinela,
                    motivoCambio = version == 1 ? null : "CENTINELA-MOTIVO",
                }, Http.Json));
            }
        }

        // El cliente lee la línea de vida.
        var respuesta = await http.GetAsync(historial);
        var texto = await respuesta.Content.ReadAsStringAsync();
        var linea = await respuesta.LeerElementosAsync<EventoHistorialDto>();

        Assert.Equal([TipoEvento.Alta, TipoEvento.Servicio, TipoEvento.CambioComponente, TipoEvento.Correccion, TipoEvento.Baja],
            linea.Select(e => e.Tipo));
        Assert.Equal(linea.Select(e => e.Fecha).Order(), linea.Select(e => e.Fecha));
        Assert.Empty(RecorridoDeRutasTests.Fugas(texto));

        var servicio = linea[1].Servicio!;
        Assert.Equal([Etapa.Ingreso, Etapa.Diagnostico, Etapa.Tratamiento, Etapa.Entrega], servicio.Etapas.Select(e => e.Etapa));
        Assert.True(servicio.Entregado);
        var diagnostico = servicio.Etapas[1];
        Assert.Equal(("Ventilador y disipador obstruidos; pasta térmica seca.", true), (diagnostico.Diagnostico, diagnostico.Corregida));
        Assert.Equal(("Memoria RAM", "16 GB"), (linea[2].Cambio!.Componente, linea[2].Cambio!.Despues));
        Assert.Equal("El diagnóstico omitía el polvo en el disipador.", linea[3].Correccion!.Motivo);
        Assert.Equal("Se reemplazó por un equipo nuevo.", linea[4].Motivo);
        var evidencia = Assert.Single(servicio.Evidencias);

        // El detalle del servicio, la evidencia y la ficha tampoco traen la parte interna.
        foreach (var ruta in new[] { $"/api/servicios/{servicioId}", $"/api/evidencias/{evidencia.Id}/contenido", $"/api/equipos/{equipo.Id}" })
        {
            var otra = await http.GetAsync(ruta);
            Assert.Equal(HttpStatusCode.OK, otra.StatusCode);
            Assert.Empty(RecorridoDeRutasTests.Fugas(await otra.Content.ReadAsStringAsync()));
        }

        Assert.Equal(16, (await (await http.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>()).Ficha!.RamGb);

        // Control: el admin sí ve la parte interna vigente de los cinco eventos.
        var interno = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/interno?tamano=100")).Content.ReadAsStringAsync();
        Assert.Contains("CENTINELA-NOTA-2", interno);
        Assert.Contains("precio centinela", RecorridoDeRutasTests.Fugas(interno));
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync($"/api/equipos/{equipo.Id}/interno")).StatusCode);
    }

    /// <summary>Exige un 2xx y, si no llega, muestra el cuerpo del error.</summary>
    private static async Task Exito(HttpResponseMessage respuesta) =>
        Assert.True(respuesta.IsSuccessStatusCode, $"Llegó {(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
}
