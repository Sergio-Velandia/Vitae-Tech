using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Npgsql;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>
/// Hace lo que la app: antes de editar, lee la versión vigente y la envía. Así cada prueba dice solo lo que le interesa. Si el
/// cuerpo ya trae la versión (también en null), no la toca: las pruebas de pantallas viejas la escriben a mano.
/// </summary>
public sealed partial class VersionAlDia(string cadenaConexion) : DelegatingHandler
{
    /// <summary>Para lo que no existe: el cuerpo es válido y la API responde 404, no 400.</summary>
    private const long SinFila = 1;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage peticion, CancellationToken ct)
    {
        var ruta = peticion.RequestUri!.AbsolutePath;
        if (peticion.Method == HttpMethod.Post && AccionDeEquipo().Match(ruta) is { Success: true } equipo)
        {
            await PonerAsync(peticion, "versionEquipo", "equipo", "id = @id", equipo, ct);
        }
        else if (peticion.Method == HttpMethod.Post && EtapasDeServicio().Match(ruta) is { Success: true } servicio)
        {
            await PonerAsync(peticion, "versionEquipo", "equipo", "id = (SELECT equipo_id FROM evento WHERE id = @id)", servicio, ct, "tratamiento");
        }
        else if (peticion.Method == HttpMethod.Post && ServiciosDeEquipo().Match(ruta) is { Success: true } nuevo)
        {
            await PonerAsync(peticion, "versionEquipo", "equipo", "id = @id", nuevo, ct, "tratamiento");
        }
        else if (peticion.Method == HttpMethod.Put && Administracion().Match(ruta) is { Success: true } dato)
        {
            await PonerAsync(peticion, "version", dato.Groups["tabla"].Value == "empresas" ? "empresa" : "usuario", "id = @id", dato, ct);
        }

        return await base.SendAsync(peticion, ct);
    }

    private async Task PonerAsync(HttpRequestMessage peticion, string campo, string tabla, string filtro, Match ruta, CancellationToken ct,
        string? seccion = null)
    {
        async Task<long> VigenteAsync()
        {
            await using var conexion = new NpgsqlConnection(cadenaConexion);
            await conexion.OpenAsync(ct);
            await using var comando = new NpgsqlCommand($"SELECT xmin::text::bigint FROM {tabla} WHERE {filtro}", conexion);
            comando.Parameters.AddWithValue("id", Guid.Parse(ruta.Groups["id"].Value));
            return await comando.ExecuteScalarAsync(ct) as long? ?? SinFila;
        }

        if (peticion.Content is MultipartFormDataContent formulario)
        {
            if (!formulario.Any(p => p.Headers.ContentDisposition?.Name?.Trim('"') == campo))
            {
                formulario.Add(new StringContent($"{await VigenteAsync()}"), campo);
            }

            return;
        }

        if (peticion.Content is null || JsonNode.Parse(await peticion.Content.ReadAsStringAsync(ct)) is not JsonObject cuerpo)
        {
            return;
        }

        var destino = seccion is null ? cuerpo : cuerpo[seccion] as JsonObject;
        if (destino is not null && !destino.ContainsKey(campo))
        {
            destino[campo] = await VigenteAsync();
            peticion.Content = JsonContent.Create(cuerpo);
        }
    }

    [GeneratedRegex("^/api/equipos/(?<id>[0-9a-f-]{36})/(confirmacion|rechazo|baja|correcciones|foto|traslados)$")]
    private static partial Regex AccionDeEquipo();

    [GeneratedRegex("^/api/servicios/(?<id>[0-9a-f-]{36})/etapas$")]
    private static partial Regex EtapasDeServicio();

    [GeneratedRegex("^/api/equipos/(?<id>[0-9a-f-]{36})/servicios$")]
    private static partial Regex ServiciosDeEquipo();

    [GeneratedRegex("^/api/(?<tabla>empresas|usuarios)/(?<id>[0-9a-f-]{36})$")]
    private static partial Regex Administracion();
}
