using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// RNF-02, la cuarta capa: un cliente nunca recibe la parte interna, por ninguna ruta.
/// <para>
/// Los equipos del cliente tienen partes internas con valores centinela en cada evento. La prueba lista todas las rutas
/// que la API registra, llama a cada una como ese cliente (con sus propios ids, también los POST que sí puede hacer) y
/// busca los centinelas en el cuerpo (en un PDF, en su texto extraído con PdfPig) y en las cabeceras. Si alguien agrega
/// una ruta sin decirle aquí cómo llamarla, la prueba falla: ninguna ruta nueva se salta la revisión.
/// </para>
/// </summary>
[Collection(ColeccionApi.Nombre)]
public partial class RecorridoDeRutasTests(ApiFixture api)
{
    internal const long PrecioCentinela = 987_654_321;
    internal const int MinutosCentinela = 4321;

    private sealed record Llamada(HttpMethod Metodo, string Ruta, HttpStatusCode Esperado, object? Cuerpo = null, bool Anonima = false,
        string? Cookie = null);

    [Fact]
    public async Task Ninguna_ruta_entrega_la_parte_interna_a_un_cliente()
    {
        // Preparación: un cliente con un equipo de historial completo y otro para la baja, con centinelas en cada evento.
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var historial = await api.Datos.CrearHistorialCompletoAsync(equipo);
        var paraBaja = await api.Datos.CrearEquipoAsync(empresa);
        var eventos = new[]
        {
            equipo.Eventos.Single().Id, historial.Servicio.Id, historial.Cambio.Id, historial.Correccion.Id,
            paraBaja.Eventos.Single().Id,
        };
        foreach (var eventoId in eventos)
        {
            // Dos versiones: la vigente y una anterior, las dos con centinelas.
            for (var i = 0; i < 2; i++)
            {
                await api.Datos.AgregarParteInternaAsync(eventoId, $"CENTINELA-INTERNO-{Guid.NewGuid():N}", PrecioCentinela,
                    MinutosCentinela, $"CENTINELA-MOTIVO-{Guid.NewGuid():N}");
            }
        }

        var tokens = await api.IniciarSesionAsync(cliente);
        var http = api.ClienteConToken(tokens.TokenAcceso);
        var anonimo = api.ClienteAnonimo();

        // Control: el detector sí encuentra los centinelas donde deben estar (el admin, en la parte interna).
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var deAdmin = await admin.GetAsync($"/api/equipos/{equipo.Id}/interno?tamano=100");

        // La foto del equipo, para que su descarga también se recorra con contenido.
        (await admin.PostAsync($"/api/equipos/{equipo.Id}/foto", AdjuntosTests.Foto())).EnsureSuccessStatusCode();
        Assert.Equal(["notas o motivo centinela", "precio centinela", "minutos centinela", "campo interno \"notas\""],
            Fugas(await deAdmin.Content.ReadAsStringAsync()).Take(4));

        var llamadas = new Dictionary<string, Llamada>
        {
            // Autenticación (login y refresh sin sesión).
            ["POST api/auth/login"] = new(HttpMethod.Post, "/api/auth/login", HttpStatusCode.OK,
                new { correo = cliente.Correo, contrasena = DatosDePrueba.Contrasena }, Anonima: true),
            ["POST api/auth/refresh"] = new(HttpMethod.Post, "/api/auth/refresh", HttpStatusCode.OK, Anonima: true,
                Cookie: (await api.IniciarSesionAsync(cliente)).RefreshToken),
            ["POST api/auth/logout"] = new(HttpMethod.Post, "/api/auth/logout", HttpStatusCode.NoContent, Anonima: true,
                Cookie: (await api.IniciarSesionAsync(cliente)).RefreshToken),
            ["GET api/auth/me"] = new(HttpMethod.Get, "/api/auth/me", HttpStatusCode.OK),
            ["POST api/invitaciones/aceptar"] = new(HttpMethod.Post, "/api/invitaciones/aceptar", HttpStatusCode.BadRequest,
                new { token = "enlace-que-no-existe", contrasena = "contrasena-larga-de-prueba" }, Anonima: true),

            ["POST api/invitaciones/consulta"] = new(HttpMethod.Post, "/api/invitaciones/consulta", HttpStatusCode.BadRequest,
                new { token = "enlace-que-no-existe" }, Anonima: true),

            // Privacidad: el aviso es público y autorizarlo otra vez no cambia nada.
            ["GET api/privacidad"] = new(HttpMethod.Get, "/api/privacidad", HttpStatusCode.OK, Anonima: true),
            ["POST api/privacidad/autorizacion"] = new(HttpMethod.Post, "/api/privacidad/autorizacion", HttpStatusCode.NoContent,
                new { versionAviso = await api.Datos.VersionDelAvisoAsync(), acepto = true }),

            // Inventario: lo que el cliente puede leer de su empresa, y sus dos escrituras (alta y baja).
            ["GET api/equipos"] = new(HttpMethod.Get, "/api/equipos?tamano=100", HttpStatusCode.OK),
            ["GET api/equipos/{id:guid}"] = new(HttpMethod.Get, $"/api/equipos/{equipo.Id}", HttpStatusCode.OK),
            ["GET api/equipos/codigo/{codigo}"] = new(HttpMethod.Get, $"/api/equipos/codigo/{equipo.CodigoQr}", HttpStatusCode.OK),
            ["GET api/equipos/{id:guid}/etiqueta"] = new(HttpMethod.Get, $"/api/equipos/{equipo.Id}/etiqueta", HttpStatusCode.OK),
            ["POST api/equipos"] = new(HttpMethod.Post, "/api/equipos", HttpStatusCode.Created, Cuerpos.EquipoDeCliente(empresa.Id)),
            ["POST api/equipos/{id:guid}/confirmacion"] = new(HttpMethod.Post, $"/api/equipos/{equipo.Id}/confirmacion",
                HttpStatusCode.Forbidden, Cuerpos.Confirmacion()),
            ["POST api/equipos/{id:guid}/rechazo"] = new(HttpMethod.Post, $"/api/equipos/{equipo.Id}/rechazo",
                HttpStatusCode.Forbidden, new { motivo = "Motivo de prueba suficientemente largo." }),
            ["POST api/equipos/{id:guid}/baja"] = new(HttpMethod.Post, $"/api/equipos/{paraBaja.Id}/baja", HttpStatusCode.OK,
                new { motivo = "Se reemplazó por un equipo nuevo (prueba)." }),

            // Historial: el cliente lo lee; registrar es del admin.
            ["GET api/equipos/{equipoId:guid}/historial"] = new(HttpMethod.Get, $"/api/equipos/{equipo.Id}/historial?tamano=100",
                HttpStatusCode.OK),
            ["GET api/servicios/{id:guid}"] = new(HttpMethod.Get, $"/api/servicios/{historial.Servicio.Id}", HttpStatusCode.OK),

            // Informes en PDF: el cliente los descarga; su texto se extrae con PdfPig antes de buscar centinelas.
            ["GET api/equipos/{id:guid}/historial.pdf"] = new(HttpMethod.Get, $"/api/equipos/{equipo.Id}/historial.pdf", HttpStatusCode.OK),
            ["GET api/servicios/{id:guid}/orden.pdf"] = new(HttpMethod.Get, $"/api/servicios/{historial.Servicio.Id}/orden.pdf?copias=todas",
                HttpStatusCode.OK),
            ["POST api/equipos/{equipoId:guid}/servicios"] = new(HttpMethod.Post, $"/api/equipos/{equipo.Id}/servicios",
                HttpStatusCode.Forbidden, new { loQueBuscaCliente = "Lo que busca el cliente (prueba)" }),
            ["POST api/equipos/{equipoId:guid}/correcciones"] = new(HttpMethod.Post, $"/api/equipos/{equipo.Id}/correcciones",
                HttpStatusCode.Forbidden, new { motivo = "Lo corrijo yo (prueba).", equipo = new { ficha = Cuerpos.Ficha() } }),
            ["POST api/servicios/{id:guid}/evidencias"] = new(HttpMethod.Post, $"/api/servicios/{historial.Servicio.Id}/evidencias",
                HttpStatusCode.Forbidden, AdjuntosTests.Formulario("resultado_herramienta", "Informe de prueba"u8.ToArray())),
            ["GET api/evidencias/{id:guid}/contenido"] = new(HttpMethod.Get, $"/api/evidencias/{historial.Evidencia.Id}/contenido",
                HttpStatusCode.OK),
            ["POST api/equipos/{id:guid}/foto"] = new(HttpMethod.Post, $"/api/equipos/{equipo.Id}/foto", HttpStatusCode.Forbidden,
                AdjuntosTests.Foto()),
            ["GET api/equipos/{id:guid}/foto"] = new(HttpMethod.Get, $"/api/equipos/{equipo.Id}/foto", HttpStatusCode.OK),
            ["POST api/servicios/{id:guid}/etapas"] = new(HttpMethod.Post, $"/api/servicios/{historial.Servicio.Id}/etapas",
                HttpStatusCode.Forbidden, new { entrega = new { } }),

            // Traslado: lo reservado y el PDF de la empresa anterior son solo del técnico.
            ["POST api/equipos/{equipoId:guid}/traslados"] = new(HttpMethod.Post, $"/api/equipos/{equipo.Id}/traslados",
                HttpStatusCode.Forbidden, new { empresaId = empresa.Id, motivo = "Motivo de prueba", diagnostico = "Diagnóstico", ficha = Cuerpos.Ficha() }),
            ["GET api/equipos/{equipoId:guid}/traslados"] = new(HttpMethod.Get, $"/api/equipos/{equipo.Id}/traslados", HttpStatusCode.Forbidden),
            ["GET api/equipos/{equipoId:guid}/traslados/componentes-cambiados"] = new(HttpMethod.Get,
                $"/api/equipos/{equipo.Id}/traslados/componentes-cambiados", HttpStatusCode.Forbidden),
            ["GET api/traslados/{id:guid}/historial.pdf"] = new(HttpMethod.Get, $"/api/traslados/{historial.Servicio.Id}/historial.pdf",
                HttpStatusCode.Forbidden),

            // Parte interna: nunca para el cliente, ni de sus propios equipos.
            ["GET api/equipos/{equipoId:guid}/interno"] = new(HttpMethod.Get, $"/api/equipos/{equipo.Id}/interno", HttpStatusCode.Forbidden),
            ["GET api/eventos/{eventoId:guid}/interno"] = new(HttpMethod.Get, $"/api/eventos/{historial.Servicio.Id}/interno",
                HttpStatusCode.Forbidden),
            ["POST api/eventos/{eventoId:guid}/interno"] = new(HttpMethod.Post, $"/api/eventos/{historial.Servicio.Id}/interno",
                HttpStatusCode.Forbidden, new { versionActual = 2, precio = 0, motivoCambio = "Gratis" }),

            // Borrado de datos personales: solo del técnico, también leerlo.
            ["GET api/supresiones"] = new(HttpMethod.Get, $"/api/supresiones", HttpStatusCode.Forbidden),
            ["POST api/supresiones"] = new(HttpMethod.Post, $"/api/supresiones", HttpStatusCode.Forbidden, new { solicitadaEn = "2026-01-05", motivo = "Lo pidió (prueba)" }),
            ["GET api/supresiones/{id:guid}"] = new(HttpMethod.Get, $"/api/supresiones/{equipo.Id}", HttpStatusCode.Forbidden),
            ["PUT api/supresiones/{id:guid}/motivo"] = new(HttpMethod.Put, $"/api/supresiones/{equipo.Id}/motivo", HttpStatusCode.Forbidden, new { motivo = "Otro motivo" }),
            ["POST api/supresiones/{id:guid}/buscar"] = new(HttpMethod.Post, $"/api/supresiones/{equipo.Id}/buscar", HttpStatusCode.Forbidden, new { fragmento = "Nombre" }),
            ["POST api/supresiones/{id:guid}/tachar"] = new(HttpMethod.Post, $"/api/supresiones/{equipo.Id}/tachar", HttpStatusCode.Forbidden,
                new { fragmento = "Nombre", registros = new[] { new { tabla = "servicio", registroId = historial.Servicio.Id, campo = "lo_que_busca_cliente" } }, confirmo = true }),
            ["GET api/supresiones/{id:guid}/archivos"] = new(HttpMethod.Get, $"/api/supresiones/{equipo.Id}/archivos?equipo={equipo.CodigoQr}", HttpStatusCode.Forbidden),
            ["GET api/supresiones/{id:guid}/archivos/{archivoId:guid}/contenido"] = new(HttpMethod.Get,
                $"/api/supresiones/{equipo.Id}/archivos/{historial.Adjunto.Id}/contenido", HttpStatusCode.Forbidden),
            ["POST api/supresiones/{id:guid}/archivos/{archivoId:guid}/borrar"] = new(HttpMethod.Post,
                $"/api/supresiones/{equipo.Id}/archivos/{historial.Adjunto.Id}/borrar", HttpStatusCode.Forbidden, new { confirmo = true }),
            ["POST api/supresiones/{id:guid}/cuenta"] = new(HttpMethod.Post, $"/api/supresiones/{equipo.Id}/cuenta", HttpStatusCode.Forbidden, new { usuarioId = cliente.Id, confirmo = true }),
            ["POST api/supresiones/{id:guid}/cierre"] = new(HttpMethod.Post, $"/api/supresiones/{equipo.Id}/cierre", HttpStatusCode.Forbidden),

            // Administración: todo 403 para el cliente.
            ["GET api/empresas"] = new(HttpMethod.Get, "/api/empresas", HttpStatusCode.Forbidden),
            ["GET api/empresas/{id:guid}"] = new(HttpMethod.Get, $"/api/empresas/{empresa.Id}", HttpStatusCode.Forbidden),
            ["POST api/empresas"] = new(HttpMethod.Post, "/api/empresas", HttpStatusCode.Forbidden, new { nombre = "Otra", tipo = "empresa" }),
            ["PUT api/empresas/{id:guid}"] = new(HttpMethod.Put, $"/api/empresas/{empresa.Id}", HttpStatusCode.Forbidden,
                new { nombre = "Otra", tipo = "empresa", activa = true }),
            ["DELETE api/empresas/{id:guid}"] = new(HttpMethod.Delete, $"/api/empresas/{empresa.Id}", HttpStatusCode.Forbidden),
            ["GET api/usuarios"] = new(HttpMethod.Get, "/api/usuarios", HttpStatusCode.Forbidden),
            ["GET api/usuarios/{id:guid}"] = new(HttpMethod.Get, $"/api/usuarios/{cliente.Id}", HttpStatusCode.Forbidden),
            ["POST api/usuarios"] = new(HttpMethod.Post, "/api/usuarios", HttpStatusCode.Forbidden,
                new { nombre = "Otro", correo = "otro@vitae.test", rol = "cliente" }),
            ["PUT api/usuarios/{id:guid}"] = new(HttpMethod.Put, $"/api/usuarios/{cliente.Id}", HttpStatusCode.Forbidden,
                new { nombre = "Otro", correo = cliente.Correo, activo = true }),
            ["DELETE api/usuarios/{id:guid}"] = new(HttpMethod.Delete, $"/api/usuarios/{cliente.Id}", HttpStatusCode.Forbidden),
            ["POST api/usuarios/{id:guid}/invitacion"] = new(HttpMethod.Post, $"/api/usuarios/{cliente.Id}/invitacion", HttpStatusCode.Forbidden),
            ["GET api/usuarios/{usuarioId:guid}/membresias"] = new(HttpMethod.Get, $"/api/usuarios/{cliente.Id}/membresias",
                HttpStatusCode.Forbidden),
            ["PUT api/usuarios/{usuarioId:guid}/membresias/{empresaId:guid}"] = new(HttpMethod.Put,
                $"/api/usuarios/{cliente.Id}/membresias/{empresa.Id}", HttpStatusCode.Forbidden),
            ["DELETE api/usuarios/{usuarioId:guid}/membresias/{empresaId:guid}"] = new(HttpMethod.Delete,
                $"/api/usuarios/{cliente.Id}/membresias/{empresa.Id}", HttpStatusCode.Forbidden),
        };

        // Toda ruta registrada tiene su llamada, y ninguna llamada apunta a una ruta que ya no existe.
        var registradas = RutasRegistradas();
        Assert.True(registradas.SetEquals(llamadas.Keys),
            $"Rutas sin llamada en esta prueba: [{string.Join(", ", registradas.Except(llamadas.Keys))}]. " +
            $"Llamadas a rutas que no existen: [{string.Join(", ", llamadas.Keys.Except(registradas))}].");

        var problemas = new List<string>();
        foreach (var (ruta, llamada) in llamadas)
        {
            using var peticion = new HttpRequestMessage(llamada.Metodo, llamada.Ruta);
            // Un formulario multipart se manda tal cual; lo demás, como JSON.
            peticion.Content = llamada.Cuerpo switch
            {
                null => null,
                HttpContent contenido => contenido,
                var cuerpo => JsonContent.Create(cuerpo, options: Http.Json),
            };
            if (llamada.Cookie is not null)
            {
                peticion.Headers.Add("Cookie", $"{VitaeTech.Api.Autenticacion.CookieSesion.Nombre}={llamada.Cookie}");
            }

            using var respuesta = await (llamada.Anonima ? anonimo : http).SendAsync(peticion);
            if (respuesta.StatusCode != llamada.Esperado)
            {
                problemas.Add($"{ruta}: se esperaba {(int)llamada.Esperado} y llegó {(int)respuesta.StatusCode}");
            }

            var cabeceras = new StringBuilder();
            foreach (var (nombre, valores) in respuesta.Headers.Concat(respuesta.Content.Headers))
            {
                cabeceras.Append(nombre).Append(": ").AppendJoin(", ", valores).Append('\n');
            }

            foreach (var fuga in Fugas(cabeceras.ToString()).Concat(Fugas(await Pdf.TextoDeRespuestaAsync(respuesta))))
            {
                problemas.Add($"{ruta}: {fuga}");
            }
        }

        Assert.True(problemas.Count == 0, string.Join("\n", problemas));
    }

    /// <summary>"MÉTODO plantilla" de cada ruta que la API registra, sin la barra inicial.</summary>
    private HashSet<string> RutasRegistradas() =>
        api.Fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["*"])
                .Select(metodo => $"{metodo} {e.RoutePattern.RawText!.TrimStart('/')}"))
            .ToHashSet();

    /// <summary>Lo que delata la parte interna en un texto: sus centinelas o el nombre de uno de sus campos.</summary>
    internal static IEnumerable<string> Fugas(string texto)
    {
        if (texto.Contains("CENTINELA-", StringComparison.Ordinal))
        {
            yield return "notas o motivo centinela";
        }

        if (Numero(PrecioCentinela).IsMatch(texto))
        {
            yield return "precio centinela";
        }

        if (Numero(MinutosCentinela).IsMatch(texto))
        {
            yield return "minutos centinela";
        }

        foreach (Match campo in CampoInterno().Matches(texto))
        {
            yield return $"campo interno \"{campo.Groups[1].Value}\"";
        }
    }

    /// <summary>
    /// El número suelto, no dentro de un Guid, una fecha o una palabra: así un Guid que contenga "4321" no da un falso
    /// positivo.
    /// </summary>
    private static Regex Numero(long numero) => new($@"(?<![0-9A-Za-z.\-]){numero}(?![0-9A-Za-z\-])", RegexOptions.CultureInvariant);

    [GeneratedRegex("\"(notas|precio|minutosInvertidos|motivoCambio)\"\\s*:", RegexOptions.CultureInvariant)]
    private static partial Regex CampoInterno();
}
