using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Inventario;

/// <summary>Equipo de cómputo.</summary>
/// <param name="Id">Identificador.</param>
/// <param name="EmpresaId">Empresa dueña del equipo.</param>
/// <param name="EmpresaNombre" example="Papelería El Trébol (ficticia)">Nombre de la empresa.</param>
/// <param name="CodigoQr" example="VT-7K2M9QXA">Código del QR pegado al equipo (único).</param>
/// <param name="Tipo" example="portátil">Tipo de equipo.</param>
/// <param name="Marca" example="Lenovo">Marca.</param>
/// <param name="Modelo" example="ThinkPad T14">Modelo.</param>
/// <param name="Serial" example="PF-0000-EJEMPLO">Serial del fabricante.</param>
/// <param name="Estado" example="activo">"pendiente", "activo" o "de_baja".</param>
/// <param name="RegistradoPor">Id del admin que lo registró.</param>
/// <param name="RegistradoEn">Fecha de registro (UTC).</param>
public sealed record EquipoDto(
    Guid Id, Guid EmpresaId, string EmpresaNombre, string CodigoQr, string Tipo, string Marca, string Modelo,
    string Serial, EstadoEquipo Estado, Guid RegistradoPor, DateTimeOffset RegistradoEn);

/// <summary>Datos para registrar un equipo.</summary>
/// <param name="EmpresaId">Empresa dueña del equipo.</param>
/// <param name="CodigoQr" example="VT-7K2M9QXA">Opcional. Si se omite, se genera uno único.</param>
/// <param name="Tipo" example="portátil">Tipo de equipo.</param>
/// <param name="Marca" example="Lenovo">Marca.</param>
/// <param name="Modelo" example="ThinkPad T14">Modelo.</param>
/// <param name="Serial" example="PF-0000-EJEMPLO">Serial del fabricante.</param>
/// <param name="Estado" example="pendiente">Por defecto, "pendiente".</param>
public sealed record CrearEquipo(
    [property: Required] Guid? EmpresaId,
    [property: StringLength(100, MinimumLength = 4), RegularExpression("^[A-Za-z0-9-]+$", ErrorMessage = "Usa solo letras, números y guiones.")] string? CodigoQr,
    [property: Required, StringLength(100, MinimumLength = 2)] string Tipo,
    [property: Required, StringLength(100, MinimumLength = 1)] string Marca,
    [property: Required, StringLength(100, MinimumLength = 1)] string Modelo,
    [property: Required, StringLength(100, MinimumLength = 1)] string Serial,
    EstadoEquipo Estado = EstadoEquipo.Pendiente);

/// <summary>Datos para actualizar un equipo. La empresa no se cambia aquí (los traslados llegan con el historial).</summary>
/// <param name="Tipo" example="portátil">Tipo de equipo.</param>
/// <param name="Marca" example="Lenovo">Marca.</param>
/// <param name="Modelo" example="ThinkPad T14 Gen 3">Modelo.</param>
/// <param name="Serial" example="PF-0000-EJEMPLO">Serial del fabricante.</param>
/// <param name="Estado" example="activo">"pendiente", "activo" o "de_baja".</param>
public sealed record ActualizarEquipo(
    [property: Required, StringLength(100, MinimumLength = 2)] string Tipo,
    [property: Required, StringLength(100, MinimumLength = 1)] string Marca,
    [property: Required, StringLength(100, MinimumLength = 1)] string Modelo,
    [property: Required, StringLength(100, MinimumLength = 1)] string Serial,
    [property: Required] EstadoEquipo? Estado);
