using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Datos.Configuraciones;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Inventario;

/// <summary>
/// Traslado de un equipo a otra empresa. Lo que no venga en la ficha queda vacío: nada de la empresa anterior pasa solo.
/// </summary>
/// <param name="EmpresaId">La empresa que recibe el equipo.</param>
/// <param name="Motivo" example="La empresa vendió el equipo.">Por qué se traslada, de 5 a 500 caracteres. Solo lo ve el técnico.</param>
/// <param name="Diagnostico" example="Enciende y funciona bien. Batería al 80 % de su capacidad.">Cómo se entrega, de 5 a 4000 caracteres. Lo lee la empresa nueva.</param>
/// <param name="Ficha">La ficha con la que sale, completa. Incluye a quién se asigna y para qué se usa en la empresa nueva.</param>
/// <param name="CodigoInterno" example="PAT-01">El de la empresa nueva. Obligatorio si el equipo no tiene serial.</param>
/// <param name="VersionEquipo" example="1042">La <c>version</c> del equipo que se estaba viendo. Si ya no es la vigente, 409.</param>
public sealed record NuevoTraslado(
    [Required(ErrorMessage = "Elige la empresa que recibe el equipo.")] Guid? EmpresaId,
    [Required(ErrorMessage = "Escribe el motivo."), StringLength(LimitesHistorial.Medio, MinimumLength = 5, ErrorMessage = "El motivo debe tener entre 5 y 500 caracteres."), SinSecretos] string Motivo,
    [Required(ErrorMessage = "Escribe cómo se entrega el equipo."), StringLength(LimitesHistorial.Largo, MinimumLength = 5, ErrorMessage = "El diagnóstico debe tener entre 5 y 4000 caracteres."), SinSecretos] string Diagnostico,
    [Required(ErrorMessage = "Envía la ficha técnica completa.")] DatosFicha? Ficha,
    [StringLength(100, MinimumLength = 1), SinSecretos] string? CodigoInterno = null,
    [Required(ErrorMessage = VersionDesactualizada.Falta)] uint? VersionEquipo = null);

/// <summary>Un traslado con lo que solo ve el técnico.</summary>
/// <param name="Id">Id del evento; con él se descarga el PDF para la empresa anterior.</param>
/// <param name="Fecha">Cuándo se trasladó (UTC).</param>
/// <param name="EmpresaOrigenId">La que lo tenía.</param>
/// <param name="EmpresaOrigenNombre" example="Papelería El Trébol (ficticia)">Su nombre.</param>
/// <param name="EmpresaDestinoId">La que lo recibió.</param>
/// <param name="EmpresaDestinoNombre" example="Veterinaria Patitas (ficticia)">Su nombre.</param>
/// <param name="Motivo">Por qué se trasladó.</param>
public sealed record TrasladoReservadoDto(
    Guid Id, DateTimeOffset Fecha, Guid EmpresaOrigenId, string EmpresaOrigenNombre, Guid EmpresaDestinoId, string EmpresaDestinoNombre, string Motivo);

/// <summary>
/// Un componente que se cambió, para proponerlo en el diagnóstico de un traslado. Sin el nombre que escribió el técnico ni lo que
/// había antes: esos textos podrían traer datos de la empresa anterior.
/// </summary>
/// <param name="Clase" example="hardware">"hardware" o "software".</param>
/// <param name="CampoFicha" example="ram_gb">El campo de la ficha que cambió, si alguno.</param>
/// <param name="Fecha">Cuándo se cambió (UTC).</param>
public sealed record ComponenteCambiadoDto(ClaseCambio Clase, CampoFicha? CampoFicha, DateTimeOffset Fecha);
