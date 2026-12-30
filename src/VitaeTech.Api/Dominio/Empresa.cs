namespace VitaeTech.Api.Dominio;

/// <summary>Cliente del técnico: una empresa o una persona natural.</summary>
public class Empresa
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Nombre { get; set; }
    public TipoEmpresa Tipo { get; set; }
    public required string Contacto { get; set; }
    public bool Activa { get; set; } = true;

    /// <summary>Control de concurrencia (xmin de PostgreSQL), como en <see cref="Equipo"/>.</summary>
    public uint Version { get; set; }

    public ICollection<Membresia> Membresias { get; } = [];
    public ICollection<Equipo> Equipos { get; } = [];
}
