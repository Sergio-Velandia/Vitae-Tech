namespace VitaeTech.Api.Dominio;

/// <summary>
/// Parte interna de un evento (RF-12, la ParteInterna del ER): notas, precio y tiempo invertido. Solo la ve el admin.
/// <para>
/// RNF-02: vive en su propia tabla y ninguna entidad navega hacia ella ni ella hacia otra, para que nadie la incluya por
/// error en una consulta. Además su filtro global solo la deja ver con alcance Total. Cambiarla crea una versión nueva
/// con motivo; la anterior se conserva (RNF-03).
/// </para>
/// </summary>
public class EventoInterno
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid EventoId { get; set; }

    /// <summary>1 para la primera; cada cambio suma una. La vigente es la de número mayor.</summary>
    public int Version { get; set; } = 1;

    public string? Notas { get; set; }

    /// <summary>Precio en pesos colombianos, entero (sin decimales).</summary>
    public long? Precio { get; set; }

    public int? MinutosInvertidos { get; set; }

    /// <summary>Por qué cambió respecto a la versión anterior. Obligatorio desde la versión 2.</summary>
    public string? MotivoCambio { get; set; }

    public DateTimeOffset Fecha { get; set; }
    public Guid AutorId { get; set; }
}
