using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Empresas;

/// <summary>Empresa o persona natural atendida por el técnico.</summary>
/// <param name="Id" example="0193b2a0-7c1e-7a4b-9f3e-2d1c0b9a8e7f">Identificador.</param>
/// <param name="Nombre" example="Papelería El Trébol (ficticia)">Nombre o razón social.</param>
/// <param name="Tipo" example="empresa">"empresa" o "persona_natural".</param>
/// <param name="Contacto" example="contacto@trebol.example">Correo o teléfono de contacto.</param>
/// <param name="Activa" example="true">Si está inactiva, sus clientes no ven sus equipos.</param>
/// <param name="Version" example="1042">Cambia cada vez que se guarda. Se devuelve al actualizarla.</param>
public sealed record EmpresaDto(Guid Id, string Nombre, TipoEmpresa Tipo, string Contacto, bool Activa, uint Version)
{
    public static EmpresaDto Desde(Empresa e) => new(e.Id, e.Nombre, e.Tipo, e.Contacto, e.Activa, e.Version);
}

/// <summary>Datos para crear una empresa.</summary>
/// <param name="Nombre" example="Papelería El Trébol (ficticia)">Nombre o razón social.</param>
/// <param name="Tipo" example="empresa">"empresa" o "persona_natural".</param>
/// <param name="Contacto" example="contacto@trebol.example">Correo o teléfono de contacto.</param>
public sealed record CrearEmpresa(
    [Required, StringLength(200, MinimumLength = 2)] string Nombre,
    [Required] TipoEmpresa? Tipo,
    [Required, StringLength(200, MinimumLength = 3)] string Contacto);

/// <summary>Datos para actualizar una empresa.</summary>
/// <param name="Nombre" example="Papelería El Trébol S.A.S. (ficticia)">Nombre o razón social.</param>
/// <param name="Tipo" example="empresa">"empresa" o "persona_natural".</param>
/// <param name="Contacto" example="soporte@trebol.example">Correo o teléfono de contacto.</param>
/// <param name="Activa" example="true">Activa o inactiva.</param>
/// <param name="Version" example="1042">La que se estaba viendo. Si ya no es la vigente, 409.</param>
public sealed record ActualizarEmpresa(
    [Required, StringLength(200, MinimumLength = 2)] string Nombre,
    [Required] TipoEmpresa? Tipo,
    [Required, StringLength(200, MinimumLength = 3)] string Contacto,
    [Required] bool? Activa,
    [Required(ErrorMessage = VersionDesactualizada.Falta)] uint? Version);
