using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Privacidad;

/// <summary>El aviso y la política de tratamiento de datos personales de una versión publicada.</summary>
/// <param name="Version" example="1">Se devuelve al autorizar.</param>
/// <param name="PublicadoEn">Desde cuándo rige.</param>
/// <param name="Aviso">El texto corto que se lee antes de autorizar. Títulos con "## ", listas con "- ", filas con "| nombre | valor |" y notas con "> ".</param>
/// <param name="Politica">La política completa, con el mismo formato.</param>
/// <param name="Responsable" example="Vitae Tech Servicio Técnico (ficticio)">Quién trata los datos.</param>
/// <param name="Correo" example="contacto@vitaetech.test">A dónde escribir para ejercer los derechos.</param>
/// <param name="Telefono" example="300 000 0000">Teléfono de contacto; null si el responsable no lo publica.</param>
public sealed record PrivacidadDto(
    int Version, DateTimeOffset PublicadoEn, string Aviso, string Politica, string Responsable, string Correo, string? Telefono);

/// <summary>Autorización del tratamiento de datos personales.</summary>
/// <param name="VersionAviso" example="1">La versión del aviso que la persona leyó.</param>
/// <param name="Acepto" example="true">Debe ser true: la casilla nunca viene marcada.</param>
public sealed record AutorizarTratamiento(
    [Required(ErrorMessage = Mensajes.FaltaVersion)] int? VersionAviso,
    bool Acepto);

/// <summary>Constancia de una autorización.</summary>
/// <param name="VersionAviso" example="1">Qué versión del aviso autorizó.</param>
/// <param name="Fecha">Cuándo.</param>
/// <param name="Medio" example="al_entrar">"invitacion", "al_entrar" o "declarada_por_tecnico".</param>
public sealed record AutorizacionDto(int VersionAviso, DateTimeOffset Fecha, MedioAutorizacion Medio);

internal static class Mensajes
{
    public const string FaltaVersion = "Falta la versión del aviso que leíste.";
    public const string FaltaCasilla = "Para seguir, marca la casilla con la que autorizas el uso de tus datos.";
}
