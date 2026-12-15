using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Empresas;

/// <summary>Empresa o persona natural atendida por el técnico.</summary>
/// <param name="Id" example="0193b2a0-7c1e-7a4b-9f3e-2d1c0b9a8e7f">Identificador.</param>
/// <param name="Nombre" example="Papelería El Trébol (ficticia)">Nombre o razón social.</param>
/// <param name="Tipo" example="empresa">"empresa" o "persona_natural".</param>
/// <param name="Contacto" example="contacto@trebol.example">Correo o teléfono de contacto.</param>
/// <param name="Activa" example="true">Si está inactiva, sus clientes no ven sus equipos.</param>
public sealed record EmpresaDto(Guid Id, string Nombre, TipoEmpresa Tipo, string Contacto, bool Activa)
{
    public static EmpresaDto Desde(Empresa e) => new(e.Id, e.Nombre, e.Tipo, e.Contacto, e.Activa);
}

/// <summary>Datos para crear una empresa.</summary>
/// <param name="Nombre" example="Papelería El Trébol (ficticia)">Nombre o razón social.</param>
/// <param name="Tipo" example="empresa">"empresa" o "persona_natural".</param>
/// <param name="Contacto" example="contacto@trebol.example">Correo o teléfono de contacto.</param>
public sealed record CrearEmpresa(
    [property: Required, StringLength(200, MinimumLength = 2)] string Nombre,
    [property: Required] TipoEmpresa? Tipo,
    [property: Required, StringLength(200, MinimumLength = 3)] string Contacto);

/// <summary>Datos para actualizar una empresa.</summary>
/// <param name="Nombre" example="Papelería El Trébol S.A.S. (ficticia)">Nombre o razón social.</param>
/// <param name="Tipo" example="empresa">"empresa" o "persona_natural".</param>
/// <param name="Contacto" example="soporte@trebol.example">Correo o teléfono de contacto.</param>
/// <param name="Activa" example="true">Activa o inactiva.</param>
public sealed record ActualizarEmpresa(
    [property: Required, StringLength(200, MinimumLength = 2)] string Nombre,
    [property: Required] TipoEmpresa? Tipo,
    [property: Required, StringLength(200, MinimumLength = 3)] string Contacto,
    [property: Required] bool? Activa);
