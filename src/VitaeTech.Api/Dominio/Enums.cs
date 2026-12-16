namespace VitaeTech.Api.Dominio;

// En la base de datos y en JSON se guardan en snake_case:
// "empresa" | "persona_natural", "admin" | "cliente", "pendiente" | "activo" | "de_baja".

public enum TipoEmpresa
{
    Empresa,
    PersonaNatural,
}

public enum Rol
{
    Admin,
    Cliente,
}

public enum EstadoEquipo
{
    Pendiente,
    Activo,
    DeBaja,
}
