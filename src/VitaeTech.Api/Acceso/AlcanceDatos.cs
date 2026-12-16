namespace VitaeTech.Api.Acceso;

/// <summary>
/// Qué datos de empresas puede ver quien hace la petición.
/// El valor por defecto es <see cref="Ninguno"/>: sin usuario identificado no se ve nada.
/// </summary>
public enum AlcanceDatos
{
    /// <summary>Nada. Es el valor por defecto (petición anónima o rol desconocido).</summary>
    Ninguno = 0,

    /// <summary>Solo las empresas activas donde el usuario tiene membresía (rol cliente).</summary>
    Empresas = 1,

    /// <summary>Todo. Se concede de forma explícita: al rol admin y a tareas del sistema (seed).</summary>
    Total = 2,
}
