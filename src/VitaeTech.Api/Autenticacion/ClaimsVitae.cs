namespace VitaeTech.Api.Autenticacion;

/// <summary>Nombres de los claims del JWT de Vitae Tech.</summary>
public static class ClaimsVitae
{
    public const string Sub = "sub";
    public const string Rol = "rol";
    public const string Nombre = "name";
    public const string Correo = "email";
}

/// <summary>Valores del claim de rol (iguales a los de la base de datos).</summary>
public static class ValoresRol
{
    public const string Admin = "admin";
    public const string Cliente = "cliente";
}

/// <summary>Nombres de las políticas de autorización.</summary>
public static class Politicas
{
    public const string SoloAdmin = "SoloAdmin";
}
