namespace VitaeTech.Api.Demo;

public enum PermisoEnDemo
{
    /// <summary>Un visitante la puede usar y gasta un registro de su cupo.</summary>
    Registra,

    /// <summary>La puede usar sin gastar cupo: no agrega nada que vean otros.</summary>
    SinCupo,

    /// <summary>No está disponible: sube archivos, o toca cuentas, empresas o borrados de datos.</summary>
    Bloqueada,
}

/// <summary>
/// Qué pasa con una ruta que escribe cuando la usa un visitante de la demo. Fuera de la demo no hace nada. Toda ruta que no sea GET la
/// lleva (DemoTests falla si a una le falta), y sin ella queda bloqueada.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class EnDemoAttribute(PermisoEnDemo permiso) : Attribute
{
    public PermisoEnDemo Permiso { get; } = permiso;
}
