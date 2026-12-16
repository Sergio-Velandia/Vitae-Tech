namespace VitaeTech.Api.Dominio;

/// <summary>Relación cliente-empresa. Un cliente puede pertenecer a varias empresas.</summary>
public class Membresia
{
    public Guid UsuarioId { get; set; }
    public Guid EmpresaId { get; set; }

    public Usuario Usuario { get; set; } = null!;
    public Empresa Empresa { get; set; } = null!;
}
