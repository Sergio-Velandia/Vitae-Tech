using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Privacidad;

/// <summary>Una columna donde alguien pudo escribir un dato personal.</summary>
/// <param name="Tabla">Tabla.</param>
/// <param name="Columna">Columna.</param>
/// <param name="Nombre">Cómo la conoce el técnico.</param>
/// <param name="Llave">Columna que identifica la fila.</param>
/// <param name="Evento">Expresión SQL del evento al que pertenece, si es del historial.</param>
/// <param name="Equipo">Expresión SQL del equipo, si no llega a él por un evento.</param>
/// <param name="EsJson">Una versión guardada: se tacha dentro de cada valor.</param>
public sealed record CampoConTexto(
    string Tabla, string Columna, string Nombre, string Llave = "evento_id", string Evento = "t.evento_id", string Equipo = "NULL::uuid", bool EsJson = false)
{
    /// <summary>
    /// La columna ya tachada. El fragmento es siempre el parámetro <c>@fragmento</c>: estos textos son constantes del código, y nunca
    /// llevan nada de lo que escribió una persona.
    /// </summary>
    public string Tachada => $"{(EsJson ? "vitae_tachar_json" : "vitae_tachar_texto")}(t.{Columna}, vitae_patron(@fragmento))";
}

/// <summary>
/// Todos los lugares donde se busca y se tacha. Es la misma lista de los triggers de la migración Supresiones. Una prueba recorre las
/// columnas de texto de la base y falla si aparece una que no esté aquí ni declarada como libre de datos personales.
/// </summary>
public static class CamposConTexto
{
    private const string PorId = "id";

    public static readonly IReadOnlyList<CampoConTexto> Todos =
    [
        .. Ficha(("asignado_a", "Asignado a"), ("ubicacion", "Ubicación"), ("horario_uso", "Horario de uso"), ("uso_principal", "Uso principal"),
            ("perifericos", "Periféricos"), ("software_principal", "Software principal"), ("antivirus", "Antivirus"), ("procesador", "Procesador"),
            ("sistema_operativo", "Sistema operativo"), ("version_so", "Versión del sistema"), ("placa_base", "Placa base"),
            ("grafica", "Gráfica"), ("fuente", "Fuente de poder"), ("red", "Red")),
        .. Equipo(("marca", "Marca"), ("modelo", "Modelo"), ("serial", "Serial"), ("codigo_interno", "Código interno")),
        new("empresa", "nombre", "Nombre de la empresa", PorId, SinEvento),
        new("empresa", "contacto", "Contacto de la empresa", PorId, SinEvento),
        new("evento", "que_le_pasa", "Qué le pasa al equipo", PorId, "t.id"),
        new("evento", "motivo", "Motivo", PorId, "t.id"),
        new("evento", "version_anterior", "Datos antes de confirmar", PorId, "t.id", EsJson: true),
        new("servicio", "lo_que_busca_cliente", "Lo que busca el cliente"),
        new("etapa_servicio", "diagnostico", "Diagnóstico", PorId, "t.servicio_id"),
        new("etapa_servicio", "solucion_propuesta", "Solución propuesta", PorId, "t.servicio_id"),
        new("etapa_servicio", "lo_que_se_hizo", "Lo que se hizo", PorId, "t.servicio_id"),
        new("etapa_servicio", "motivo", "Por qué se hizo", PorId, "t.servicio_id"),
        new("etapa_servicio", "observacion", "Observación", PorId, "t.servicio_id"),
        new("cambio_componente", "componente", "Componente"),
        new("cambio_componente", "antes", "Lo que había antes"),
        new("cambio_componente", "despues", "Lo que quedó"),
        new("correccion", "motivo", "Motivo de la corrección"),
        new("correccion", "version_anterior", "Versión anterior de una corrección", EsJson: true),
        new("correccion", "version_nueva", "Versión nueva de una corrección", EsJson: true),
        new("correccion_dato_personal", "valor_anterior", "Asignado a, antes de una corrección", PorId, "t.correccion_id"),
        new("correccion_dato_personal", "valor_nuevo", "Asignado a, después de una corrección", PorId, "t.correccion_id"),
        new("evidencia", "descripcion", "Descripción de una evidencia", PorId, "t.servicio_id"),
        new("evento_interno", "notas", "Notas internas", PorId),
        new("evento_interno", "motivo_cambio", "Motivo de un cambio en la parte interna", PorId),
        new("traslado", "diagnostico", "Diagnóstico del traslado"),
        new("traslado_reservado", "motivo", "Motivo del traslado"),
        new("traslado_reservado", "datos_anteriores", "Ficha guardada al trasladar", EsJson: true),
        new("supresion", "motivo", "Motivo de otra solicitud de borrado", PorId, SinEvento),
    ];

    private const string SinEvento = "NULL::uuid";

    /// <summary>
    /// Busca en todas las columnas a la vez. Un equipo o un evento que no se encuentra deja su parte vacía: la coincidencia sale igual.
    /// </summary>
    public static readonly string SqlBuscar = $"""
        WITH hallado AS (
            {string.Join("\n    UNION ALL\n    ", Todos.Select((c, i) => $"""
                SELECT {i} AS orden, t.{c.Llave} AS registro_id, to_jsonb(t.{c.Columna}) AS antes, to_jsonb({c.Tachada}) AS despues,
                       {c.Evento} AS evento_id, {c.Equipo} AS equipo_id
                  FROM {c.Tabla} t WHERE t.{c.Columna} IS DISTINCT FROM {c.Tachada}
                """))}
        )
        SELECT h.orden, h.registro_id, h.antes::text AS antes, h.despues::text AS despues, q.codigo_qr, q.marca || ' ' || q.modelo AS equipo,
               e.tipo AS tipo_evento, e.fecha, em.nombre AS empresa
          FROM hallado h
          LEFT JOIN evento e ON e.id = h.evento_id
          LEFT JOIN equipo q ON q.id = COALESCE(h.equipo_id, e.equipo_id)
          LEFT JOIN empresa em ON em.id = COALESCE(e.empresa_id, q.empresa_id)
         ORDER BY q.codigo_qr NULLS FIRST, h.orden, e.fecha, h.registro_id
         LIMIT @limite
        """;

    /// <summary>Los equipos de unas filas, para que un formulario abierto desde antes no devuelva lo borrado.</summary>
    public static string SqlTocarEquipos(CampoConTexto c) => $"""
        UPDATE equipo SET marca = marca WHERE id IN (
            SELECT COALESCE({c.Equipo}, e.equipo_id) FROM {c.Tabla} t LEFT JOIN evento e ON e.id = {c.Evento} WHERE t.{c.Llave} = ANY(@ids))
        """;

    public static string SqlTachar(CampoConTexto c) => $"""
        UPDATE {c.Tabla} t SET {c.Columna} = {c.Tachada} WHERE t.{c.Llave} = ANY(@ids) AND t.{c.Columna} IS DISTINCT FROM {c.Tachada}
        """;

    private static IEnumerable<CampoConTexto> Ficha(params (string Columna, string Nombre)[] columnas) =>
        columnas.Select(c => new CampoConTexto("ficha_tecnica", c.Columna, c.Nombre, "equipo_id", SinEvento, "t.equipo_id"));

    private static IEnumerable<CampoConTexto> Equipo(params (string Columna, string Nombre)[] columnas) =>
        columnas.Select(c => new CampoConTexto("equipo", c.Columna, c.Nombre, PorId, SinEvento, "t.id"));
}
