using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Datos.Configuraciones;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Inventario;

/// <summary>Equipo de cómputo con su ficha técnica.</summary>
/// <param name="Id">Identificador.</param>
/// <param name="EmpresaId">Empresa dueña del equipo.</param>
/// <param name="EmpresaNombre" example="Papelería El Trébol (ficticia)">Nombre de la empresa.</param>
/// <param name="CodigoQr" example="VT-7K2M9QXA">Código VT del QR pegado al equipo (único).</param>
/// <param name="Tipo" example="portatil">"escritorio", "portatil", "todo_en_uno" o "servidor".</param>
/// <param name="Marca" example="Lenovo">Marca.</param>
/// <param name="Modelo" example="ThinkPad T14">Modelo.</param>
/// <param name="Serial" example="PF-0000-EJEMPLO">Serial del fabricante, si tiene uno visible.</param>
/// <param name="CodigoInterno" example="TREB-CONT-01">Código interno, si no tiene serial visible.</param>
/// <param name="Estado" example="activo">"pendiente", "activo", "de_baja" o "rechazado".</param>
/// <param name="RegistradoEn">Fecha de registro (UTC). Vacía para un cliente si lo registró otra empresa, antes de un traslado.</param>
/// <param name="EnLaEmpresaDesde">Desde cuándo es de su empresa actual (UTC): el último traslado o, si no hubo, el registro.</param>
/// <param name="Ficha">Ficha técnica. Vacía mientras el técnico no confirme un equipo que registró un cliente.</param>
/// <param name="TieneFoto">Si la ficha tiene foto: se descarga en <c>GET /api/equipos/{id}/foto</c>.</param>
/// <param name="Version" example="1042">Cambia cada vez que cambia el equipo. Se devuelve como <c>versionEquipo</c> al editarlo.</param>
public sealed record EquipoDto(
    Guid Id, Guid EmpresaId, string EmpresaNombre, string CodigoQr, TipoEquipo Tipo, string Marca, string Modelo,
    string? Serial, string? CodigoInterno, EstadoEquipo Estado, DateTimeOffset? RegistradoEn, DateTimeOffset EnLaEmpresaDesde,
    FichaTecnicaDto? Ficha, bool TieneFoto, uint Version)
{
    /// <summary>El servicio en curso o, si no hay, el último entregado (RF-15). Vacío si nunca tuvo uno.</summary>
    public UltimoServicioDto? UltimoServicio { get; init; }

    /// <summary>Lo que contó el cliente al registrarlo: la propuesta de "lo que busca el cliente" al confirmar.</summary>
    public string? QueLePasa { get; init; }

    /// <summary>Por qué se rechazó el registro. Vacío si no se rechazó.</summary>
    public string? MotivoRechazo { get; init; }

    /// <summary>Si la foto se borró porque tenía datos personales. Solo al pedir un equipo; en las listas es siempre false.</summary>
    public bool FotoBorrada { get; init; }
}

/// <summary>El servicio más reciente de un equipo (RF-15).</summary>
/// <param name="Id">Id del servicio, para <c>GET /api/servicios/{id}</c>.</param>
/// <param name="NumeroOrden" example="128">Número de la orden de servicio.</param>
/// <param name="Etapa" example="entrega">Etapa en la que va: "ingreso", "diagnostico", "tratamiento" o "entrega".</param>
/// <param name="Fecha">La de entrega si ya se entregó; la de ingreso si sigue en curso. Con sus correcciones.</param>
public sealed record UltimoServicioDto(Guid Id, long NumeroOrden, Etapa Etapa, DateTimeOffset Fecha);

/// <summary>Equipos que piden atención del técnico (RF-18), para <c>?atencion=</c>.</summary>
public enum Atencion
{
    /// <summary>Con un servicio sin entregar.</summary>
    EnCurso,

    /// <summary>Activos, sin servicio abierto y con más de seis meses desde la última entrega (o desde que el equipo es de la empresa).</summary>
    SinServicio,
}

/// <summary>Ficha técnica de un equipo. Nunca incluye claves de licencia ni contraseñas.</summary>
/// <param name="Procesador" example="Intel Core i5-1235U">Procesador.</param>
/// <param name="RamGb" example="16">Memoria RAM en GB.</param>
/// <param name="AlmacenamientoTipo" example="ssd">"hdd", "ssd", "nvme", "emmc" u "otro".</param>
/// <param name="AlmacenamientoGb" example="512">Capacidad del almacenamiento en GB.</param>
/// <param name="SistemaOperativo" example="Windows 11 Pro">Sistema operativo.</param>
/// <param name="VersionSo" example="24H2">Versión del sistema operativo.</param>
/// <param name="UsoPrincipal" example="Contabilidad">Uso principal: contabilidad, diseño, recepción…</param>
/// <param name="AsignadoA" example="Área de contabilidad">Área o cargo al que está asignado. Mejor el área que el nombre de una persona.</param>
/// <param name="FechaCompra" example="2024-03-14">Fecha de compra.</param>
/// <param name="GarantiaHasta" example="2027-03-14">Fin de la garantía.</param>
/// <param name="PlacaBase" example="Lenovo 21AH">Placa base.</param>
/// <param name="Grafica" example="Intel Iris Xe">Tarjeta gráfica.</param>
/// <param name="Fuente" example="Adaptador USB-C de 65 W">Fuente de poder.</param>
/// <param name="Red" example="Wi-Fi 6 y Ethernet">Red.</param>
/// <param name="Perifericos" example="Monitor de 24 pulgadas, teclado y mouse inalámbricos">Periféricos.</param>
/// <param name="EstadoFisico" example="bueno">"bueno", "regular" o "malo".</param>
/// <param name="SoftwarePrincipal" example="Office 2021 Hogar y Empresas, programa contable">Software principal.</param>
/// <param name="Antivirus" example="Microsoft Defender">Antivirus.</param>
/// <param name="LicenciasAlDia" example="true">Si las licencias están al día. Nunca se guarda la clave.</param>
/// <param name="Ubicacion" example="Oficina 2, segundo piso">Ubicación física.</param>
/// <param name="HorarioUso" example="Lunes a viernes, 8:00 a 17:00">Horario de uso.</param>
public sealed record FichaTecnicaDto(
    string Procesador, int RamGb, TipoAlmacenamiento AlmacenamientoTipo, int AlmacenamientoGb,
    string SistemaOperativo, string VersionSo, string UsoPrincipal, string AsignadoA,
    DateOnly? FechaCompra, DateOnly? GarantiaHasta, string? PlacaBase, string? Grafica, string? Fuente, string? Red,
    string? Perifericos, EstadoFisico? EstadoFisico, string? SoftwarePrincipal, string? Antivirus, bool? LicenciasAlDia,
    string? Ubicacion, string? HorarioUso);

/// <summary>Datos de la ficha técnica. Ningún campo admite claves de licencia ni contraseñas.</summary>
/// <param name="Procesador" example="Intel Core i5-1235U">Procesador.</param>
/// <param name="RamGb" example="16">Memoria RAM en GB, de 1 a 4096.</param>
/// <param name="AlmacenamientoTipo" example="ssd">"hdd", "ssd", "nvme", "emmc" u "otro".</param>
/// <param name="AlmacenamientoGb" example="512">Capacidad en GB.</param>
/// <param name="SistemaOperativo" example="Windows 11 Pro">Sistema operativo.</param>
/// <param name="VersionSo" example="24H2">Versión del sistema operativo.</param>
/// <param name="UsoPrincipal" example="Contabilidad">Uso principal.</param>
/// <param name="AsignadoA" example="Área de contabilidad">Área o cargo. Evita escribir nombres de personas.</param>
/// <param name="FechaCompra" example="2024-03-14">Opcional. No puede ser futura.</param>
/// <param name="GarantiaHasta" example="2027-03-14">Opcional. No puede ser anterior a la compra.</param>
/// <param name="PlacaBase" example="Lenovo 21AH">Opcional.</param>
/// <param name="Grafica" example="Intel Iris Xe">Opcional.</param>
/// <param name="Fuente" example="Adaptador USB-C de 65 W">Opcional.</param>
/// <param name="Red" example="Wi-Fi 6 y Ethernet">Opcional.</param>
/// <param name="Perifericos" example="Monitor de 24 pulgadas, teclado y mouse inalámbricos">Opcional.</param>
/// <param name="EstadoFisico" example="bueno">Opcional: "bueno", "regular" o "malo".</param>
/// <param name="SoftwarePrincipal" example="Office 2021 Hogar y Empresas, programa contable">Opcional.</param>
/// <param name="Antivirus" example="Microsoft Defender">Opcional.</param>
/// <param name="LicenciasAlDia" example="true">Opcional: sí o no. Nunca la clave.</param>
/// <param name="Ubicacion" example="Oficina 2, segundo piso">Opcional.</param>
/// <param name="HorarioUso" example="Lunes a viernes, 8:00 a 17:00">Opcional.</param>
public sealed record DatosFicha(
    [Required, StringLength(LimitesFicha.Corto, MinimumLength = 2), SinSecretos] string Procesador,
    [Range(1, 4096)] int RamGb,
    [Required] TipoAlmacenamiento? AlmacenamientoTipo,
    [Range(1, 1_000_000)] int AlmacenamientoGb,
    [Required, StringLength(LimitesFicha.Corto, MinimumLength = 2), SinSecretos] string SistemaOperativo,
    [Required, StringLength(LimitesFicha.Corto, MinimumLength = 1), SinSecretos] string VersionSo,
    [Required, StringLength(LimitesFicha.Corto, MinimumLength = 2), SinSecretos] string UsoPrincipal,
    [Required, StringLength(LimitesFicha.Corto, MinimumLength = 2), SinSecretos] string AsignadoA,
    DateOnly? FechaCompra = null,
    DateOnly? GarantiaHasta = null,
    [StringLength(LimitesFicha.Corto), SinSecretos] string? PlacaBase = null,
    [StringLength(LimitesFicha.Corto), SinSecretos] string? Grafica = null,
    [StringLength(LimitesFicha.Corto), SinSecretos] string? Fuente = null,
    [StringLength(LimitesFicha.Corto), SinSecretos] string? Red = null,
    [StringLength(LimitesFicha.Largo), SinSecretos] string? Perifericos = null,
    EstadoFisico? EstadoFisico = null,
    [StringLength(LimitesFicha.Largo), SinSecretos] string? SoftwarePrincipal = null,
    [StringLength(LimitesFicha.Corto), SinSecretos] string? Antivirus = null,
    bool? LicenciasAlDia = null,
    [StringLength(LimitesFicha.Corto), SinSecretos] string? Ubicacion = null,
    [StringLength(LimitesFicha.Corto), SinSecretos] string? HorarioUso = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        if (FechaCompra > hoy)
        {
            yield return new ValidationResult("La fecha de compra no puede ser futura.", [nameof(FechaCompra)]);
        }

        if (FechaCompra is not null && GarantiaHasta < FechaCompra)
        {
            yield return new ValidationResult("La garantía no puede terminar antes de la compra.", [nameof(GarantiaHasta)]);
        }
    }
}

/// <summary>
/// Datos para registrar un equipo. El cliente envía solo la identificación y qué le pasa al equipo; el admin, la
/// identificación completa y la ficha técnica.
/// </summary>
/// <param name="EmpresaId">Empresa dueña del equipo. Un cliente solo puede usar una de sus empresas.</param>
/// <param name="CodigoQr" example="VT-7K2M9QXA">Opcional y solo para el admin. Si se omite, se genera uno único.</param>
/// <param name="Tipo" example="portatil">"escritorio", "portatil", "todo_en_uno" o "servidor".</param>
/// <param name="Marca" example="Lenovo">Marca.</param>
/// <param name="Modelo" example="ThinkPad T14">Modelo.</param>
/// <param name="Serial" example="PF-0000-EJEMPLO">Serial del fabricante. Para el admin, obligatorio si no hay código interno.</param>
/// <param name="CodigoInterno" example="TREB-CONT-01">Código interno, para equipos sin serial visible.</param>
/// <param name="Ficha">Ficha técnica. Obligatoria y solo para el admin: si registra un cliente, la completa el técnico al confirmar.</param>
/// <param name="LoQueBuscaCliente" example="Instalar el programa contable y revisar por qué se calienta.">Opcional y solo para el admin: abre el primer servicio del equipo en Ingreso.</param>
/// <param name="QueLePasa">Obligatorio y solo para el cliente: qué le pasa al equipo, de 5 a 4000 caracteres.</param>
public sealed record CrearEquipo(
    [Required] Guid? EmpresaId,
    [StringLength(100, MinimumLength = 4), RegularExpression("^[A-Za-z0-9-]+$", ErrorMessage = "Usa solo letras, números y guiones."), SinSecretos] string? CodigoQr,
    [Required] TipoEquipo? Tipo,
    [Required, StringLength(100, MinimumLength = 1), SinSecretos] string Marca,
    [Required, StringLength(100, MinimumLength = 1), SinSecretos] string Modelo,
    [StringLength(100, MinimumLength = 1), SinSecretos] string? Serial,
    [StringLength(100, MinimumLength = 1), SinSecretos] string? CodigoInterno,
    DatosFicha? Ficha,
    [StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "Lo que busca el cliente debe tener entre 5 y 4000 caracteres."), SinSecretos] string? LoQueBuscaCliente = null,
    [StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "Lo que le pasa al equipo debe tener entre 5 y 4000 caracteres."), SinSecretos] string? QueLePasa = null)
{
    /// <summary>Lo que falta o sobra según quién registra: el cliente no tiene por qué saber los datos técnicos.</summary>
    internal IEnumerable<ValidationResult> ErroresDelAdmin()
    {
        if (Ficha is null)
        {
            yield return new ValidationResult("Envía la ficha técnica completa.", [nameof(Ficha)]);
        }

        if (!string.IsNullOrWhiteSpace(QueLePasa))
        {
            yield return new ValidationResult("Este campo es del cliente. Usa \"loQueBuscaCliente\" para abrir el primer servicio.", [nameof(QueLePasa)]);
        }

        foreach (var error in ValidacionEquipo.SerialOCodigoInterno(Serial, CodigoInterno))
        {
            yield return error;
        }
    }

    /// <inheritdoc cref="ErroresDelAdmin"/>
    internal IEnumerable<ValidationResult> ErroresDelCliente()
    {
        if (!string.IsNullOrWhiteSpace(CodigoQr))
        {
            yield return new ValidationResult("El código VT lo asigna el técnico. Deja este campo vacío.", [nameof(CodigoQr)]);
        }

        if (Ficha is not null)
        {
            yield return new ValidationResult("La ficha técnica la completa el técnico al confirmar el equipo. Deja este campo vacío.", [nameof(Ficha)]);
        }

        if (!string.IsNullOrWhiteSpace(LoQueBuscaCliente))
        {
            yield return new ValidationResult("Lo que buscas lo registra el técnico al confirmar el equipo. Cuenta qué le pasa en \"queLePasa\".", [nameof(LoQueBuscaCliente)]);
        }

        if (string.IsNullOrWhiteSpace(QueLePasa))
        {
            yield return new ValidationResult("Cuenta qué le pasa al equipo.", [nameof(QueLePasa)]);
        }
    }
}

/// <summary>Identificación corregida de un equipo. Reemplaza la anterior completa.</summary>
/// <param name="Tipo" example="portatil">"escritorio", "portatil", "todo_en_uno" o "servidor".</param>
/// <param name="Marca" example="Lenovo">Marca.</param>
/// <param name="Modelo" example="ThinkPad T14 Gen 3">Modelo.</param>
/// <param name="Serial" example="PF-0000-EJEMPLO">Serial del fabricante. Obligatorio si no hay código interno.</param>
/// <param name="CodigoInterno" example="TREB-CONT-01">Código interno, para equipos sin serial visible.</param>
public sealed record DatosIdentificacion(
    [Required] TipoEquipo? Tipo,
    [Required, StringLength(100, MinimumLength = 1), SinSecretos] string Marca,
    [Required, StringLength(100, MinimumLength = 1), SinSecretos] string Modelo,
    [StringLength(100, MinimumLength = 1), SinSecretos] string? Serial,
    [StringLength(100, MinimumLength = 1), SinSecretos] string? CodigoInterno) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        ValidacionEquipo.SerialOCodigoInterno(Serial, CodigoInterno);
}

/// <summary>
/// Confirmación de un equipo pendiente. Lo que busca el cliente es obligatorio: abre el primer servicio del equipo.
/// La identificación y la ficha son opcionales: si vienen, corrigen los datos y la versión anterior queda guardada en
/// el evento. La ficha es obligatoria si el equipo aún no tiene una (RF-06), y la identificación si no tiene serial ni
/// código interno.
/// </summary>
/// <param name="LoQueBuscaCliente" example="Instalar el programa contable y revisar por qué se calienta.">Lo que pide el cliente en esta primera visita, de 5 a 4000 caracteres.</param>
/// <param name="Identificacion">Opcional: tipo, marca, modelo, serial y código interno corregidos.</param>
/// <param name="Ficha">Opcional: ficha técnica completa corregida. Obligatoria si el equipo no tiene ficha.</param>
/// <param name="VersionEquipo" example="1042">La <c>version</c> del equipo que se estaba viendo. Si ya no es la vigente, 409.</param>
public sealed record ConfirmarEquipo(
    [Required(ErrorMessage = "Escribe lo que busca el cliente: abre el primer servicio del equipo."), StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "Lo que busca el cliente debe tener entre 5 y 4000 caracteres."), SinSecretos] string LoQueBuscaCliente,
    DatosIdentificacion? Identificacion = null,
    DatosFicha? Ficha = null,
    [Required(ErrorMessage = VersionDesactualizada.Falta)] uint? VersionEquipo = null);

/// <summary>Motivo de un rechazo o de una baja.</summary>
/// <param name="Motivo" example="El equipo se dañó sin reparación posible y se reemplazó.">Obligatorio, de 5 a 500 caracteres.</param>
/// <param name="VersionEquipo" example="1042">La <c>version</c> del equipo que se estaba viendo. Si ya no es la vigente, 409.</param>
public sealed record DatosMotivo(
    [Required(ErrorMessage = "Escribe el motivo."), StringLength(500, MinimumLength = 5, ErrorMessage = "El motivo debe tener entre 5 y 500 caracteres."), SinSecretos] string Motivo,
    [Required(ErrorMessage = VersionDesactualizada.Falta)] uint? VersionEquipo = null);

internal static class ValidacionEquipo
{
    public static IEnumerable<ValidationResult> SerialOCodigoInterno(string? serial, string? codigoInterno)
    {
        if (string.IsNullOrWhiteSpace(serial) && string.IsNullOrWhiteSpace(codigoInterno))
        {
            yield return new ValidationResult(
                "Escribe el serial del fabricante o, si el equipo no tiene uno visible, un código interno.",
                ["Serial", "CodigoInterno"]);
        }
    }

    /// <summary>Recorta y convierte en null un texto opcional vacío.</summary>
    public static string? Opcional(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
