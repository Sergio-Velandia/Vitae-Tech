namespace VitaeTech.Api.Tests.Infra;

/// <summary>Cuerpos JSON válidos para la API, como diccionarios para poder cambiar un campo en cada prueba.</summary>
public static class Cuerpos
{
    /// <summary>Ficha técnica con todos los obligatorios llenos (datos ficticios).</summary>
    public static Dictionary<string, object?> Ficha() => new()
    {
        ["procesador"] = "Intel Core i5-1235U",
        ["ramGb"] = 16,
        ["almacenamientoTipo"] = "ssd",
        ["almacenamientoGb"] = 512,
        ["sistemaOperativo"] = "Windows 11 Pro",
        ["versionSo"] = "24H2",
        ["usoPrincipal"] = "Contabilidad",
        ["asignadoA"] = "Área de contabilidad",
    };

    /// <summary>Alta válida de un cliente: sin ficha, con lo que le pasa al equipo.</summary>
    public static Dictionary<string, object?> EquipoDeCliente(Guid empresaId) =>
        Equipo(empresaId).Con("ficha", null).Con("queLePasa", "Se apaga solo al rato de encenderlo (prueba).");

    /// <summary>Alta válida del admin para <paramref name="empresaId"/>, con serial único y su ficha.</summary>
    public static Dictionary<string, object?> Equipo(Guid empresaId) => new()
    {
        ["empresaId"] = empresaId,
        ["tipo"] = "portatil",
        ["marca"] = "Lenovo",
        ["modelo"] = "ThinkPad T14",
        ["serial"] = $"SN-{Guid.NewGuid():N}"[..14].ToUpperInvariant(),
        ["ficha"] = Ficha(),
    };

    /// <summary>Confirmación válida: solo lo que busca el cliente, que abre el primer servicio.</summary>
    public static Dictionary<string, object?> Confirmacion() => new()
    {
        ["loQueBuscaCliente"] = "Revisar el equipo y dejarlo listo (prueba)",
    };

    /// <summary>Copia de <paramref name="cuerpo"/> con un campo cambiado (null lo quita).</summary>
    public static Dictionary<string, object?> Con(this Dictionary<string, object?> cuerpo, string campo, object? valor)
    {
        var copia = new Dictionary<string, object?>(cuerpo);
        if (valor is null)
        {
            copia.Remove(campo);
        }
        else
        {
            copia[campo] = valor;
        }

        return copia;
    }
}
