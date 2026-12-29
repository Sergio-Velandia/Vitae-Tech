using System.Globalization;
using System.Text.Json;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Informes;

/// <summary>
/// Cómo se escriben los datos en los documentos: fechas en hora de Colombia y valores con su nombre en español.
/// No depende de la cultura del servidor ni de su base de zonas horarias: el resultado es el mismo en Windows, en
/// Docker y en la CI.
/// </summary>
internal static class TextosPdf
{
    /// <summary>Colombia está en UTC−5 todo el año, sin horario de verano desde 1993.</summary>
    public static readonly TimeSpan DesfaseColombia = TimeSpan.FromHours(-5);

    public const string NotaHora = "Fechas y horas en hora de Colombia.";

    public const string EtapaCorregida = "Se corrigió después: la corrección, con su motivo, está en la línea de vida.";

    private static readonly string[] Meses =
    [
        "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre",
    ];

    public static string Fecha(DateTimeOffset fecha)
    {
        var local = fecha.ToOffset(DesfaseColombia);
        return Fecha(DateOnly.FromDateTime(local.DateTime));
    }

    public static string Fecha(DateOnly fecha) => $"{fecha.Day} de {Meses[fecha.Month - 1]} de {fecha.Year}";

    /// <summary>Solo la hora, en hora de Colombia: "16:05".</summary>
    public static string Hora(DateTimeOffset fecha) => fecha.ToOffset(DesfaseColombia).ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string FechaHora(DateTimeOffset fecha)
    {
        var local = fecha.ToOffset(DesfaseColombia);
        return $"{Fecha(fecha)}, {local.Hour:D2}:{local.Minute:D2}";
    }

    /// <summary>2026-12-26, para el nombre de un archivo.</summary>
    public static string FechaDeArchivo(DateTimeOffset fecha) =>
        fecha.ToOffset(DesfaseColombia).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>El número de la orden con seis cifras, como en un talonario: 000128.</summary>
    public static string NumeroOrden(long numero) => numero.ToString("D6", CultureInfo.InvariantCulture);

    public static string Nombre(Etapa etapa) => etapa switch
    {
        Etapa.Ingreso => "Ingreso",
        Etapa.Diagnostico => "Diagnóstico",
        Etapa.Tratamiento => "Tratamiento",
        _ => "Entrega",
    };

    public static string Nombre(TipoEquipo tipo) => tipo switch
    {
        TipoEquipo.Escritorio => "Escritorio",
        TipoEquipo.Portatil => "Portátil",
        TipoEquipo.TodoEnUno => "Todo en uno",
        _ => "Servidor",
    };

    public static string Nombre(EstadoEquipo estado) => estado switch
    {
        EstadoEquipo.Pendiente => "Pendiente de revisión",
        EstadoEquipo.Activo => "Activo",
        EstadoEquipo.DeBaja => "De baja",
        _ => "Rechazado",
    };

    public static string Nombre(TipoAlmacenamiento tipo) => tipo switch
    {
        TipoAlmacenamiento.Hdd => "HDD",
        TipoAlmacenamiento.Ssd => "SSD",
        TipoAlmacenamiento.Nvme => "NVMe",
        TipoAlmacenamiento.Emmc => "eMMC",
        _ => "Otro",
    };

    public static string Nombre(EstadoFisico estado) => estado switch
    {
        EstadoFisico.Bueno => "Bueno",
        EstadoFisico.Regular => "Regular",
        _ => "Malo",
    };

    public static string Nombre(TipoEvidencia tipo) => tipo switch
    {
        TipoEvidencia.ResultadoHerramienta => "Resultado de herramienta",
        TipoEvidencia.Foto => "Foto",
        _ => "Captura",
    };

    /// <summary>Quién registró un evento. Los documentos nombran el rol, no a la persona: circulan impresos.</summary>
    public static string Quien(Rol rol) => rol == Rol.Admin ? "el técnico" : "el cliente";

    public static string SiNo(bool valor) => valor ? "Sí" : "No";

    /// <summary>Nombre de un campo de la ficha que un cambio de componente actualizó.</summary>
    public static string Nombre(CampoFicha campo) => NombreCampo(JsonNamingPolicy.CamelCase.ConvertName(campo.ToString()));

    /// <summary>Nombre de un campo de las versiones de una corrección (claves camelCase).</summary>
    public static string NombreCampo(string clave) => clave switch
    {
        "tipo" => "Tipo",
        "marca" => "Marca",
        "modelo" => "Modelo",
        "serial" => "Serial",
        "codigoInterno" => "Código interno",
        "procesador" => "Procesador",
        "ramGb" => "RAM",
        "almacenamientoTipo" => "Tipo de almacenamiento",
        "almacenamientoGb" => "Almacenamiento",
        "sistemaOperativo" => "Sistema operativo",
        "versionSo" => "Versión del sistema",
        "usoPrincipal" => "Uso principal",
        "fechaCompra" => "Fecha de compra",
        "garantiaHasta" => "Garantía hasta",
        "placaBase" => "Placa base",
        "grafica" => "Gráfica",
        "fuente" => "Fuente de poder",
        "red" => "Red",
        "perifericos" => "Periféricos",
        "estadoFisico" => "Estado físico",
        "softwarePrincipal" => "Software principal",
        "antivirus" => "Antivirus",
        "licenciasAlDia" => "Licencias al día",
        "ubicacion" => "Ubicación",
        "horarioUso" => "Horario de uso",
        "fotoAdjuntoId" => "Foto del equipo",
        "loQueBuscaCliente" => "Lo que busca el cliente",
        "diagnostico" => "Diagnóstico",
        "solucionPropuesta" => "Solución propuesta",
        "loQueSeHizo" => "Lo que se hizo",
        "motivo" => "Por qué se hizo",
        "observacion" => "Observación",
        "fecha" => "Fecha",
        "componente" => "Componente",
        "antes" => "Antes",
        "despues" => "Después",
        _ => clave,
    };

    /// <summary>Un valor de las versiones de una corrección, escrito para leerlo.</summary>
    public static string ValorCampo(string clave, JsonElement valor)
    {
        if (clave == "fotoAdjuntoId")
        {
            // El id del archivo no le dice nada a quien lee.
            return valor.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? "sin foto" : "con foto";
        }

        // Undefined: el campo no estaba en la versión anterior.
        if (valor.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return "(vacío)";
        }

        if (valor.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return SiNo(valor.GetBoolean());
        }

        if (valor.ValueKind == JsonValueKind.Number)
        {
            return clave is "ramGb" or "almacenamientoGb" ? $"{valor.GetRawText()} GB" : valor.GetRawText();
        }

        var texto = valor.ValueKind == JsonValueKind.String ? valor.GetString()! : valor.GetRawText();
        return clave switch
        {
            "fecha" when DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha) => FechaHora(fecha),
            "fechaCompra" or "garantiaHasta" when DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia) => Fecha(dia),
            "tipo" when ConvertidorEnumSnakeCase<TipoEquipo>.Valores.Contains(texto) => Nombre(ConvertidorEnumSnakeCase<TipoEquipo>.DesdeTexto(texto)),
            "almacenamientoTipo" when ConvertidorEnumSnakeCase<TipoAlmacenamiento>.Valores.Contains(texto) => Nombre(ConvertidorEnumSnakeCase<TipoAlmacenamiento>.DesdeTexto(texto)),
            "estadoFisico" when ConvertidorEnumSnakeCase<EstadoFisico>.Valores.Contains(texto) => Nombre(ConvertidorEnumSnakeCase<EstadoFisico>.DesdeTexto(texto)),
            _ => texto,
        };
    }
}
