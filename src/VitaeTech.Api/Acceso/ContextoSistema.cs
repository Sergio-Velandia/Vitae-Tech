namespace VitaeTech.Api.Acceso;

/// <summary>
/// Contexto para tareas internas sin usuario (seed, migraciones, pruebas).
/// Se usa a propósito y nunca dentro de una petición HTTP.
/// </summary>
public sealed class ContextoSistema : IContextoUsuario
{
    public static readonly ContextoSistema Instancia = new();

    public Guid? UsuarioId => null;
    public AlcanceDatos Alcance => AlcanceDatos.Total;
}
