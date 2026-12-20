using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Inventario;

/// <summary>
/// Aplica y compara los datos corregibles de un equipo (identificación y ficha). Lo usan la confirmación y las
/// correcciones, para que las dos traten igual los mismos datos.
/// </summary>
public static class DatosEquipo
{
    /// <summary>Clave de "asignado a" en el JSON de la ficha. Nunca entra en una versión guardada (Ley 1581).</summary>
    public const string ClaveAsignadoA = "asignadoA";

    /// <summary>Como la API: camelCase y enums en snake_case. Los null se escriben (una corrección puede vaciar un campo).</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    /// <summary>
    /// Identificación y ficha como JSON, sin "asignado a", para compararlas y guardar la versión anterior. Ese dato
    /// personal no entra en las versiones porque son inmutables y la Fase 5 debe poder borrarlo.
    /// </summary>
    public static string Instantanea(Equipo e) => new JsonObject
    {
        ["identificacion"] = Identificacion(e),
        ["ficha"] = Ficha(e.Ficha),
    }.ToJsonString(Json);

    /// <summary>Tipo, marca, modelo, serial y código interno.</summary>
    public static JsonObject Identificacion(Equipo e) => JsonSerializer.SerializeToNode(
        new { tipo = e.Tipo, marca = e.Marca, modelo = e.Modelo, serial = e.Serial, codigoInterno = e.CodigoInterno }, Json)!.AsObject();

    /// <summary>La ficha sin "asignado a", o null si el equipo no tiene ficha.</summary>
    public static JsonObject? Ficha(FichaTecnica? ficha)
    {
        if (ficha is null)
        {
            return null;
        }

        var json = JsonSerializer.SerializeToNode(AFichaDto(ficha), Json)!.AsObject();
        json.Remove(ClaveAsignadoA);
        return json;
    }

    public static FichaTecnicaDto AFichaDto(FichaTecnica f) => new(
        f.Procesador, f.RamGb, f.AlmacenamientoTipo, f.AlmacenamientoGb, f.SistemaOperativo, f.VersionSo, f.UsoPrincipal,
        f.AsignadoA, f.FechaCompra, f.GarantiaHasta, f.PlacaBase, f.Grafica, f.Fuente, f.Red, f.Perifericos, f.EstadoFisico,
        f.SoftwarePrincipal, f.Antivirus, f.LicenciasAlDia, f.Ubicacion, f.HorarioUso);

    public static void AplicarIdentificacion(Equipo equipo, DatosIdentificacion d)
    {
        equipo.Tipo = d.Tipo!.Value;
        equipo.Marca = d.Marca.Trim();
        equipo.Modelo = d.Modelo.Trim();
        equipo.Serial = ValidacionEquipo.Opcional(d.Serial);
        equipo.CodigoInterno = ValidacionEquipo.Opcional(d.CodigoInterno);
    }

    public static FichaTecnica NuevaFicha(DatosFicha d)
    {
        var ficha = new FichaTecnica
        {
            Procesador = d.Procesador.Trim(),
            SistemaOperativo = d.SistemaOperativo.Trim(),
            VersionSo = d.VersionSo.Trim(),
            UsoPrincipal = d.UsoPrincipal.Trim(),
            AsignadoA = d.AsignadoA.Trim(),
        };
        AplicarFicha(ficha, d);
        return ficha;
    }

    public static void AplicarFicha(FichaTecnica f, DatosFicha d)
    {
        f.Procesador = d.Procesador.Trim();
        f.RamGb = d.RamGb;
        f.AlmacenamientoTipo = d.AlmacenamientoTipo!.Value;
        f.AlmacenamientoGb = d.AlmacenamientoGb;
        f.SistemaOperativo = d.SistemaOperativo.Trim();
        f.VersionSo = d.VersionSo.Trim();
        f.UsoPrincipal = d.UsoPrincipal.Trim();
        f.AsignadoA = d.AsignadoA.Trim();
        f.FechaCompra = d.FechaCompra;
        f.GarantiaHasta = d.GarantiaHasta;
        f.PlacaBase = ValidacionEquipo.Opcional(d.PlacaBase);
        f.Grafica = ValidacionEquipo.Opcional(d.Grafica);
        f.Fuente = ValidacionEquipo.Opcional(d.Fuente);
        f.Red = ValidacionEquipo.Opcional(d.Red);
        f.Perifericos = ValidacionEquipo.Opcional(d.Perifericos);
        f.EstadoFisico = d.EstadoFisico;
        f.SoftwarePrincipal = ValidacionEquipo.Opcional(d.SoftwarePrincipal);
        f.Antivirus = ValidacionEquipo.Opcional(d.Antivirus);
        f.LicenciasAlDia = d.LicenciasAlDia;
        f.Ubicacion = ValidacionEquipo.Opcional(d.Ubicacion);
        f.HorarioUso = ValidacionEquipo.Opcional(d.HorarioUso);
    }
}
