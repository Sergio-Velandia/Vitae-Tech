using System.Text.Json;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Historial;

/// <summary>
/// El formato de las versiones que guarda una corrección de un evento, y cómo se aplican. Cada versión es un objeto JSON
/// con solo los campos corregidos; un campo con null quedó vacío.
/// <list type="bullet">
/// <item>Etapa: <c>{"etapa": "diagnostico", "diagnostico": "…", "fecha": "…"}</c>. En Ingreso, lo que busca el cliente también.</item>
/// <item>Cambio de componente: <c>{"componente": "…", "antes": "…", "despues": "…"}</c>.</item>
/// </list>
/// </summary>
public static class VersionVigente
{
    public const string ClaveEtapa = "etapa";
    public const string LoQueBuscaCliente = "loQueBuscaCliente";
    public const string Diagnostico = "diagnostico";
    public const string SolucionPropuesta = "solucionPropuesta";
    public const string LoQueSeHizo = "loQueSeHizo";
    public const string Motivo = "motivo";
    public const string Observacion = "observacion";
    public const string Fecha = "fecha";
    public const string Componente = "componente";
    public const string Antes = "antes";
    public const string Despues = "despues";

    /// <summary>La etapa que corrige una versión, o null si no es de una etapa.</summary>
    public static Etapa? EtapaCorregida(JsonElement version) =>
        version.TryGetProperty(ClaveEtapa, out var etapa) && etapa.GetString() is { } texto
            ? ConvertidorEnumSnakeCase<Etapa>.DesdeTexto(texto)
            : null;

    public static EtapaDto Aplicar(EtapaDto etapa, JsonElement version) => etapa with
    {
        Diagnostico = Texto(version, Diagnostico, etapa.Diagnostico),
        SolucionPropuesta = Texto(version, SolucionPropuesta, etapa.SolucionPropuesta),
        LoQueSeHizo = Texto(version, LoQueSeHizo, etapa.LoQueSeHizo),
        Motivo = Texto(version, Motivo, etapa.Motivo),
        Observacion = Texto(version, Observacion, etapa.Observacion),
        Fecha = version.TryGetProperty(Fecha, out var fecha) ? fecha.GetDateTimeOffset() : etapa.Fecha,
        Corregida = true,
    };

    public static CambioDto Aplicar(CambioDto cambio, JsonElement version) => cambio with
    {
        Componente = Texto(version, Componente, cambio.Componente)!,
        Antes = Texto(version, Antes, cambio.Antes),
        Despues = Texto(version, Despues, cambio.Despues),
        Corregido = true,
    };

    /// <summary>El valor del campo en la versión, o <paramref name="actual"/> si la versión no lo corrige.</summary>
    public static string? Texto(JsonElement version, string clave, string? actual) =>
        version.TryGetProperty(clave, out var valor) ? (valor.ValueKind == JsonValueKind.Null ? null : valor.GetString()) : actual;
}
