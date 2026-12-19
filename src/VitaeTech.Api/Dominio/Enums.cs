namespace VitaeTech.Api.Dominio;

// En la base de datos y en JSON se guardan en snake_case:
// "empresa" | "persona_natural", "admin" | "cliente", "pendiente" | "activo" | "de_baja" | "rechazado".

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
    Rechazado,
}

// Tipos de evento de la Fase 2: "alta" | "confirmacion" | "rechazo" | "baja". Los demás llegan en la Fase 3.
public enum TipoEvento
{
    Alta,
    Confirmacion,
    Rechazo,
    Baja,
}

// "escritorio" | "portatil" | "todo_en_uno" | "servidor". Solo equipos de cómputo.
public enum TipoEquipo
{
    Escritorio,
    Portatil,
    TodoEnUno,
    Servidor,
}

// "hdd" | "ssd" | "nvme" | "emmc" | "otro".
public enum TipoAlmacenamiento
{
    Hdd,
    Ssd,
    Nvme,
    Emmc,
    Otro,
}

// "bueno" | "regular" | "malo".
public enum EstadoFisico
{
    Bueno,
    Regular,
    Malo,
}
