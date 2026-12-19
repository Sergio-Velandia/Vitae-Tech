using System.ComponentModel.DataAnnotations;

namespace VitaeTech.Api.Usuarios;

/// <summary>
/// Configuración de los enlaces de invitación (sección "Invitaciones"). La dirección del frontend vive en
/// <see cref="OpcionesApp"/>.
/// </summary>
public sealed class OpcionesInvitacion
{
    public const string Seccion = "Invitaciones";

    /// <summary>Horas de vigencia de un enlace, de 1 a 720.</summary>
    [Range(1, 720, ErrorMessage = "Invitaciones:HorasVigencia debe estar entre 1 y 720.")]
    public int HorasVigencia { get; set; } = 72;
}
