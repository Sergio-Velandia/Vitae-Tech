namespace VitaeTech.Api.Dominio;

/// <summary>Persona que inicia sesión: el admin (técnico) o un cliente.</summary>
public class Usuario
{
    /// <summary>El nombre que queda en el historial cuando se borran sus datos.</summary>
    public const string NombreBorrado = "Persona eliminada";

    /// <summary>Un correo que no puede existir (el dominio .invalid está reservado) y que no se repite.</summary>
    public static string CorreoBorrado(Guid id) => $"borrado-{id}@vitaetech.invalid";

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Nombre { get; set; }

    /// <summary>Único. Se guarda normalizado en minúsculas.</summary>
    public required string Correo { get; set; }

    public string HashContrasena { get; set; } = string.Empty;
    public Rol Rol { get; set; }
    public bool Activo { get; set; } = true;

    /// <summary>Fecha en que se borraron sus datos personales (Ley 1581). Si tiene valor, no puede entrar.</summary>
    public DateTimeOffset? DatosBorradosEn { get; set; }

    /// <summary>Control de concurrencia (xmin de PostgreSQL), como en <see cref="Equipo"/>.</summary>
    public uint Version { get; set; }

    public ICollection<Membresia> Membresias { get; } = [];
    public ICollection<Autorizacion> Autorizaciones { get; } = [];

    public bool PuedeIniciarSesion => Activo && DatosBorradosEn is null;
}
