namespace VitaeTech.Api.Dominio;

/// <summary>
/// El equipo pasó a otra empresa (RF-20). El evento es de la empresa que lo recibe: es lo primero que ella ve de él. Lo que no debe
/// ver (de dónde vino y por qué) va aparte, en <see cref="TrasladoReservado"/>.
/// </summary>
public class Traslado
{
    /// <summary>Llave: el evento de tipo traslado.</summary>
    public Guid EventoId { get; set; }

    /// <summary>Cómo llega el equipo. Lo escribe el técnico y lo lee la empresa nueva.</summary>
    public required string Diagnostico { get; set; }

    public EventoTraslado Evento { get; set; } = null!;
}

/// <summary>
/// Lo que solo ve el técnico de un traslado: origen, destino, motivo y los datos del equipo como estaban ese día, con los que se
/// arma el PDF de la empresa anterior.
/// <para>
/// Mismo aislamiento que la parte interna (<see cref="EventoInterno"/>): tabla propia, sin navegaciones en ningún sentido y un
/// filtro global que solo la deja ver con alcance Total.
/// </para>
/// </summary>
public class TrasladoReservado
{
    public Guid EventoId { get; set; }
    public Guid EmpresaOrigenId { get; set; }
    public Guid EmpresaDestinoId { get; set; }
    public required string Motivo { get; set; }

    /// <summary>JSON con la identificación y la ficha antes del traslado, sin "asignado a" (Ley 1581).</summary>
    public required string DatosAnteriores { get; set; }
}

/// <summary>
/// Un cambio de componente que movió una pieza desde o hacia otro equipo también es de ese otro equipo. Esta fila (vista
/// <c>pieza_movida</c>, solo lectura) lo dice, y lo mismo de las correcciones de ese cambio. Así, si uno de los dos equipos cambia
/// de empresa, la que conserva el otro no pierde ese registro.
/// </summary>
public class PiezaMovida
{
    public Guid EventoId { get; init; }

    /// <summary>El otro equipo: el que dio o recibió la pieza.</summary>
    public Guid EquipoId { get; init; }

    /// <summary>La empresa del evento.</summary>
    public Guid EmpresaId { get; init; }
}
