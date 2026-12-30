using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Datos.Configuraciones;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Historial;

// ---- Entrada (solo admin) ----

/// <summary>
/// Abre un servicio (etapa Ingreso). Si el técnico lo anota después de trabajar, puede traer también las etapas
/// siguientes, en orden: Diagnóstico, Tratamiento y Entrega.
/// </summary>
/// <param name="LoQueBuscaCliente" example="El portátil se pone lento al abrir el programa contable.">Lo que pide el cliente, de 5 a 4000 caracteres.</param>
/// <param name="Fecha">Fecha de ingreso (UTC). Por defecto, ahora. No puede ser futura.</param>
/// <param name="Diagnostico">Opcional: el diagnóstico, si ya se hizo.</param>
/// <param name="Tratamiento">Opcional: lo que se hizo. Exige el diagnóstico.</param>
/// <param name="Entrega">Opcional: la entrega. Exige el tratamiento.</param>
public sealed record NuevoServicio(
    [Required(ErrorMessage = "Escribe lo que busca el cliente."), StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "Lo que busca el cliente debe tener entre 5 y 4000 caracteres."), SinSecretos] string LoQueBuscaCliente,
    DateTimeOffset? Fecha = null,
    DatosDiagnostico? Diagnostico = null,
    DatosTratamiento? Tratamiento = null,
    DatosEntrega? Entrega = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Tratamiento is not null && Diagnostico is null)
        {
            yield return new ValidationResult("El tratamiento va después del diagnóstico: envía también el diagnóstico.", [nameof(Diagnostico)]);
        }

        if (Entrega is not null && Tratamiento is null)
        {
            yield return new ValidationResult("La entrega va después del tratamiento: envía también el tratamiento.", [nameof(Tratamiento)]);
        }

        foreach (var error in ValidacionFechas.NoFutura(Fecha, nameof(Fecha)))
        {
            yield return error;
        }
    }
}

/// <summary>Avanza un servicio a su etapa siguiente. Envía solo una de las tres partes: la de la etapa que sigue.</summary>
/// <param name="Diagnostico">Si el servicio está en Ingreso.</param>
/// <param name="Tratamiento">Si el servicio está en Diagnóstico.</param>
/// <param name="Entrega">Si el servicio está en Tratamiento.</param>
public sealed record AvanceServicio(DatosDiagnostico? Diagnostico, DatosTratamiento? Tratamiento, DatosEntrega? Entrega) : IValidatableObject
{
    /// <summary>La etapa que trae el cuerpo; nula si no trae exactamente una.</summary>
    public Etapa? EtapaEnviada() => (Diagnostico, Tratamiento, Entrega) switch
    {
        (not null, null, null) => Dominio.Etapa.Diagnostico,
        (null, not null, null) => Dominio.Etapa.Tratamiento,
        (null, null, not null) => Dominio.Etapa.Entrega,
        _ => null,
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EtapaEnviada() is null)
        {
            yield return new ValidationResult(
                "Envía una sola etapa: \"diagnostico\", \"tratamiento\" o \"entrega\", la que sigue en el servicio.",
                [nameof(Diagnostico), nameof(Tratamiento), nameof(Entrega)]);
        }
    }
}

/// <summary>Etapa Diagnóstico.</summary>
/// <param name="Fecha">Fecha (UTC). Por defecto, ahora. No puede ser futura ni anterior a la etapa previa.</param>
/// <param name="Diagnostico" example="Solo tiene 8 GB de RAM y el uso llega al 100 % con el programa contable abierto.">Lo que se encontró.</param>
/// <param name="SolucionPropuesta" example="Ampliar la RAM a 16 GB con un módulo adicional.">Lo que se propone hacer.</param>
/// <param name="Observacion">Opcional.</param>
public sealed record DatosDiagnostico(
    DateTimeOffset? Fecha,
    [Required(ErrorMessage = "Escribe el diagnóstico."), StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "El diagnóstico debe tener entre 5 y 4000 caracteres."), SinSecretos] string Diagnostico,
    [Required(ErrorMessage = "Escribe la solución propuesta."), StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "La solución propuesta debe tener entre 5 y 4000 caracteres."), SinSecretos] string SolucionPropuesta,
    [StringLength(LimitesHistorial.Largo), SinSecretos] string? Observacion = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) => ValidacionFechas.NoFutura(Fecha, nameof(Fecha));
}

/// <summary>Etapa Tratamiento: lo que se hizo, por qué, y los cambios de componentes o de software.</summary>
/// <param name="Fecha">Fecha (UTC). Por defecto, ahora. No puede ser futura ni anterior a la etapa previa.</param>
/// <param name="LoQueSeHizo" example="Se instaló un módulo de 8 GB DDR4 en la ranura libre y se probó la memoria.">Lo que se hizo.</param>
/// <param name="Motivo" example="Con 16 GB el programa contable deja de usar el archivo de paginación.">Por qué se hizo.</param>
/// <param name="Observacion">Opcional.</param>
/// <param name="Cambios">Opcional: componentes o software que cambiaron (máximo 20). Cada uno queda como evento.</param>
/// <param name="VersionEquipo" example="1042">La <c>version</c> del equipo que se estaba viendo: sus piezas cambian la ficha. Si ya no es la vigente, 409.</param>
public sealed record DatosTratamiento(
    DateTimeOffset? Fecha,
    [Required(ErrorMessage = "Escribe lo que se hizo."), StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "Lo que se hizo debe tener entre 5 y 4000 caracteres."), SinSecretos] string LoQueSeHizo,
    [Required(ErrorMessage = "Escribe por qué se hizo."), StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "El porqué debe tener entre 5 y 4000 caracteres."), SinSecretos] string Motivo,
    [StringLength(LimitesHistorial.Largo), SinSecretos] string? Observacion = null,
    [MaxLength(20, ErrorMessage = "Registra como máximo 20 cambios por tratamiento.")] IReadOnlyList<DatosCambio>? Cambios = null,
    [Required(ErrorMessage = VersionDesactualizada.Falta)] uint? VersionEquipo = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) => ValidacionFechas.NoFutura(Fecha, nameof(Fecha));
}

/// <summary>Etapa Entrega: cierra el servicio.</summary>
/// <param name="Fecha">Fecha (UTC). Por defecto, ahora. No puede ser futura ni anterior a la etapa previa.</param>
/// <param name="Observacion" example="Se entrega funcionando; el programa contable responde con normalidad.">Opcional: cómo se entrega.</param>
public sealed record DatosEntrega(
    DateTimeOffset? Fecha,
    [StringLength(LimitesHistorial.Largo), SinSecretos] string? Observacion = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) => ValidacionFechas.NoFutura(Fecha, nameof(Fecha));
}

/// <summary>
/// Un componente o un software que cambió. Si toca un dato de la ficha (RAM, almacenamiento, procesador, sistema
/// operativo…), envía el campo y su valor nuevo: la ficha se actualiza en la misma operación.
/// </summary>
/// <param name="Clase" example="hardware">"hardware" o "software".</param>
/// <param name="Componente" example="Memoria RAM">Qué cambió.</param>
/// <param name="Antes" example="8 GB DDR4 (un módulo)">Lo que había. Vacío si se instaló algo nuevo.</param>
/// <param name="Despues" example="16 GB DDR4 (dos módulos)">Lo que quedó. Vacío si se retiró sin reemplazo.</param>
/// <param name="CampoFicha" example="ram_gb">Opcional: campo de la ficha que cambia.</param>
/// <param name="ValorFicha" example="16">Valor nuevo de ese campo, obligatorio si se envía el campo.</param>
/// <param name="EquipoOrigenId">Opcional: equipo de la misma empresa del que salió la pieza instalada.</param>
/// <param name="EquipoDestinoId">Opcional: equipo de la misma empresa al que fue la pieza retirada.</param>
public sealed record DatosCambio(
    [Required(ErrorMessage = "Indica si el cambio es de hardware o de software.")] ClaseCambio? Clase,
    [Required(ErrorMessage = "Escribe qué componente cambió."), StringLength(LimitesHistorial.Corto, MinimumLength = 2), SinSecretos] string Componente,
    [StringLength(LimitesHistorial.Medio), SinSecretos] string? Antes = null,
    [StringLength(LimitesHistorial.Medio), SinSecretos] string? Despues = null,
    CampoFicha? CampoFicha = null,
    [StringLength(LimitesFicha.Largo), SinSecretos] string? ValorFicha = null,
    Guid? EquipoOrigenId = null,
    Guid? EquipoDestinoId = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Antes) && string.IsNullOrWhiteSpace(Despues))
        {
            yield return new ValidationResult("Escribe lo que había, lo que quedó o las dos cosas.", [nameof(Antes), nameof(Despues)]);
        }

        if (CampoFicha is null != string.IsNullOrWhiteSpace(ValorFicha))
        {
            yield return new ValidationResult("Envía el campo de la ficha junto con su valor nuevo, o ninguno de los dos.",
                [nameof(CampoFicha), nameof(ValorFicha)]);
        }
        else if (CampoFicha is { } campo && CamposFicha.Validar(campo, ValorFicha!) is { } error)
        {
            yield return new ValidationResult(error, [nameof(ValorFicha)]);
        }
    }
}

internal static class ValidacionFechas
{
    /// <summary>Margen para relojes un poco adelantados.</summary>
    public static readonly TimeSpan Tolerancia = TimeSpan.FromMinutes(5);

    public static IEnumerable<ValidationResult> NoFutura(DateTimeOffset? fecha, string campo)
    {
        if (fecha > DateTimeOffset.UtcNow + Tolerancia)
        {
            yield return new ValidationResult("La fecha no puede ser futura.", [campo]);
        }
    }
}

// ---- Salida (los dos roles; ningún DTO de este archivo tiene campos internos) ----

/// <summary>Un servicio con sus etapas y sus cambios de componente.</summary>
/// <param name="Id">Id del evento del servicio.</param>
/// <param name="EquipoId">Equipo atendido.</param>
/// <param name="NumeroOrden" example="128">Número de la orden de servicio.</param>
/// <param name="Fecha">Fecha de ingreso (UTC).</param>
/// <param name="AutorId">Id de quien lo abrió.</param>
/// <param name="AutorNombre" example="Técnico Vitae">Nombre de quien lo abrió.</param>
/// <param name="LoQueBuscaCliente">Lo que pidió el cliente.</param>
/// <param name="EtapaActual" example="diagnostico">"ingreso", "diagnostico", "tratamiento" o "entrega".</param>
/// <param name="Entregado">True si ya llegó a Entrega.</param>
/// <param name="Etapas">Etapas alcanzadas, en orden.</param>
/// <param name="Cambios">Cambios de componente o de software registrados en este servicio.</param>
/// <param name="Evidencias">Evidencias del servicio, de la más antigua a la más reciente.</param>
public sealed record ServicioDto(
    Guid Id, Guid EquipoId, long NumeroOrden, DateTimeOffset Fecha, Guid AutorId, string AutorNombre, string LoQueBuscaCliente,
    Etapa EtapaActual, bool Entregado, IReadOnlyList<EtapaDto> Etapas, IReadOnlyList<CambioDto> Cambios,
    IReadOnlyList<EvidenciaDto> Evidencias);

/// <summary>Una evidencia del servicio: resultado de una herramienta, foto o captura. El archivo se descarga aparte.</summary>
/// <param name="Id">Identificador; el archivo está en <c>GET /api/evidencias/{id}/contenido</c>.</param>
/// <param name="Tipo" example="foto">"resultado_herramienta", "foto" o "captura".</param>
/// <param name="Descripcion" example="Temperatura del procesador antes de limpiar el ventilador.">Qué muestra.</param>
/// <param name="TipoContenido" example="image/jpeg">"image/jpeg", "image/png", "application/pdf" o "text/plain".</param>
/// <param name="Tamano" example="245760">Bytes del archivo.</param>
/// <param name="Fecha">Cuándo se subió (UTC).</param>
/// <param name="AutorId">Quién la subió.</param>
/// <param name="AutorNombre" example="Técnico Vitae">Su nombre.</param>
/// <param name="Borrada" example="false">Si el archivo se borró porque tenía datos personales: en su lugar hay una imagen que lo dice.</param>
public sealed record EvidenciaDto(
    Guid Id, TipoEvidencia Tipo, string? Descripcion, string TipoContenido, int Tamano, DateTimeOffset Fecha, Guid AutorId,
    string AutorNombre, bool Borrada);

/// <summary>Una etapa alcanzada por un servicio.</summary>
/// <param name="Etapa" example="diagnostico">"ingreso", "diagnostico", "tratamiento" o "entrega".</param>
/// <param name="Fecha">Fecha (UTC).</param>
/// <param name="AutorId">Id de quien la registró.</param>
/// <param name="AutorNombre" example="Técnico Vitae">Nombre de quien la registró.</param>
/// <param name="Diagnostico">Solo en Diagnóstico.</param>
/// <param name="SolucionPropuesta">Solo en Diagnóstico.</param>
/// <param name="LoQueSeHizo">Solo en Tratamiento.</param>
/// <param name="Motivo">Por qué se hizo; solo en Tratamiento.</param>
/// <param name="Observacion">Opcional en cualquier etapa.</param>
/// <param name="Corregida">Si el texto se corrigió: se muestra la versión vigente y la anterior está en la corrección.</param>
public sealed record EtapaDto(
    Etapa Etapa, DateTimeOffset Fecha, Guid AutorId, string AutorNombre, string? Diagnostico, string? SolucionPropuesta,
    string? LoQueSeHizo, string? Motivo, string? Observacion, bool Corregida = false);

/// <summary>Un cambio de componente o de software.</summary>
/// <param name="Id">Id del evento del cambio.</param>
/// <param name="EquipoCodigo" example="VT-TREB0001">Código VT del equipo en el que se hizo. Si una pieza pasó de un equipo a
/// otro, el cambio sale en la línea de vida de los dos. Vacío, como los demás datos del otro equipo, si hoy es de otra empresa.</param>
/// <param name="ServicioId">Servicio en el que se hizo.</param>
/// <param name="NumeroOrden" example="128">Número de la orden de ese servicio.</param>
/// <param name="Clase" example="hardware">"hardware" o "software".</param>
/// <param name="Componente" example="Memoria RAM">Qué cambió.</param>
/// <param name="Antes" example="8 GB DDR4 (un módulo)">Lo que había.</param>
/// <param name="Despues" example="16 GB DDR4 (dos módulos)">Lo que quedó.</param>
/// <param name="CampoFicha" example="ram_gb">Campo de la ficha que se actualizó, si alguno.</param>
/// <param name="EquipoOrigenId">Equipo del que salió la pieza instalada, si alguno.</param>
/// <param name="EquipoOrigenCodigo" example="VT-TREB0002">Su código VT.</param>
/// <param name="EquipoDestinoId">Equipo al que fue la pieza retirada, si alguno.</param>
/// <param name="EquipoDestinoCodigo" example="VT-TREB0002">Su código VT.</param>
/// <param name="Corregido">Si se corrigió: se muestra la versión vigente y la anterior está en la corrección.</param>
public sealed record CambioDto(
    Guid Id, string? EquipoCodigo, Guid? ServicioId, long? NumeroOrden, ClaseCambio Clase, string Componente, string? Antes, string? Despues,
    CampoFicha? CampoFicha, Guid? EquipoOrigenId, string? EquipoOrigenCodigo, Guid? EquipoDestinoId, string? EquipoDestinoCodigo,
    bool Corregido = false);

/// <summary>Una corrección: qué se corrigió, por qué, y la versión anterior y la nueva.</summary>
/// <param name="Objetivo" example="evento">"evento" o "equipo".</param>
/// <param name="EventoCorregidoId">Evento corregido, si el objetivo es un evento.</param>
/// <param name="Motivo">Por qué se corrigió.</param>
/// <param name="VersionAnterior">Los campos corregidos tal como estaban.</param>
/// <param name="VersionNueva">Los mismos campos ya corregidos.</param>
/// <param name="DatosPersonales">Cambios de datos personales ("asignado a"), que van aparte de las versiones.</param>
public sealed record CorreccionDto(ObjetivoCorreccion Objetivo, Guid? EventoCorregidoId, string Motivo, JsonElement VersionAnterior,
    JsonElement VersionNueva, IReadOnlyList<DatoPersonalCorregidoDto> DatosPersonales);

/// <summary>El cambio de un dato personal dentro de una corrección. La Fase 5 podrá anonimizarlo.</summary>
/// <param name="Campo" example="asignado_a">Hoy solo "asignado_a".</param>
/// <param name="ValorAnterior">Lo que había.</param>
/// <param name="ValorNuevo">Lo que quedó.</param>
public sealed record DatoPersonalCorregidoDto(string Campo, string? ValorAnterior, string? ValorNuevo);

/// <summary>Un evento de la línea de vida del equipo, con su detalle según el tipo.</summary>
/// <param name="Id">Identificador.</param>
/// <param name="Tipo" example="servicio">"alta", "confirmacion", "rechazo", "baja", "servicio", "cambio_componente", "correccion" o "traslado".</param>
/// <param name="Fecha">Fecha del evento (UTC).</param>
/// <param name="AutorId">Id de quien lo registró.</param>
/// <param name="AutorNombre" example="Técnico Vitae">Nombre de quien lo registró, aunque hoy esté desactivado.</param>
/// <param name="RolAutor" example="admin">"admin" o "cliente".</param>
/// <param name="Motivo">Motivo de un rechazo o de una baja.</param>
/// <param name="VersionAnterior">En una confirmación: los datos anteriores, si el admin los corrigió al confirmar.</param>
/// <param name="Servicio">En un servicio: su detalle, con etapas y cambios.</param>
/// <param name="Cambio">En un cambio de componente: su detalle.</param>
/// <param name="Correccion">En una corrección: su detalle.</param>
public sealed record EventoHistorialDto(
    Guid Id, TipoEvento Tipo, DateTimeOffset Fecha, Guid AutorId, string AutorNombre, Rol RolAutor, string? Motivo,
    JsonElement? VersionAnterior, ServicioDto? Servicio, CambioDto? Cambio, CorreccionDto? Correccion)
{
    /// <summary>En el alta de un cliente: lo que contó que le pasa al equipo.</summary>
    public string? QueLePasa { get; init; }

    /// <summary>En un traslado: cómo llegó el equipo a esta empresa.</summary>
    public TrasladoDto? Traslado { get; init; }
}

/// <summary>Lo que se ve de un traslado. De dónde vino y por qué solo lo ve el técnico, en <c>GET /api/equipos/{id}/traslados</c>.</summary>
/// <param name="Diagnostico">Cómo llegó el equipo.</param>
public sealed record TrasladoDto(string Diagnostico);

/// <summary>El orden de la línea de vida, para <c>?orden=</c>.</summary>
public enum OrdenHistorial
{
    /// <summary>Del evento más antiguo al más reciente. Es el del PDF.</summary>
    Cronologico,

    /// <summary>Del más reciente al más antiguo. Es el de la app.</summary>
    Reciente,
}
