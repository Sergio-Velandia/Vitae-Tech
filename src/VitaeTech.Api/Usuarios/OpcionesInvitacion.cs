using System.ComponentModel.DataAnnotations;

namespace VitaeTech.Api.Usuarios;

/// <summary>Configuración de los enlaces de invitación (sección "Invitaciones").</summary>
public sealed class OpcionesInvitacion
{
    public const string Seccion = "Invitaciones";

    /// <summary>
    /// Dirección del frontend. El enlace queda como {UrlApp}/invitacion#token=…: el token va después del "#", así el
    /// navegador no lo envía al servidor ni lo deja en registros de acceso.
    /// </summary>
    [Required, Url]
    public string UrlApp { get; set; } = "http://localhost:5173";

    /// <summary>Horas de vigencia de un enlace.</summary>
    [Range(1, 720)]
    public int HorasVigencia { get; set; } = 72;
}
