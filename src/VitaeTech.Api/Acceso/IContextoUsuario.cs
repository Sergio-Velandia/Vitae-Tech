namespace VitaeTech.Api.Acceso;

/// <summary>Quién hace la petición y qué alcance de datos tiene. Lo lee el filtro global de EF.</summary>
public interface IContextoUsuario
{
    Guid? UsuarioId { get; }
    AlcanceDatos Alcance { get; }
}
