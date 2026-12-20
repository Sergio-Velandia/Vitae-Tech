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

// "alta" | "confirmacion" | "rechazo" | "baja" | "servicio" | "cambio_componente" | "correccion".
// El traslado entre empresas llega en la Fase 5 (ver docs/decisiones.md).
public enum TipoEvento
{
    Alta,
    Confirmacion,
    Rechazo,
    Baja,
    Servicio,
    CambioComponente,
    Correccion,
}

// Etapas de un servicio, en orden: "ingreso" | "diagnostico" | "tratamiento" | "entrega". Solo avanzan.
public enum Etapa
{
    Ingreso,
    Diagnostico,
    Tratamiento,
    Entrega,
}

// "hardware" | "software": RF-10 registra cambios de componentes o de software.
public enum ClaseCambio
{
    Hardware,
    Software,
}

// Campos de la ficha que un cambio de componente puede actualizar. Mismo nombre que la columna de ficha_tecnica.
public enum CampoFicha
{
    Procesador,
    RamGb,
    AlmacenamientoTipo,
    AlmacenamientoGb,
    SistemaOperativo,
    VersionSo,
    PlacaBase,
    Grafica,
    Fuente,
    Red,
    Perifericos,
    SoftwarePrincipal,
    Antivirus,
}

// Qué corrige una corrección: "evento" (una etapa de un servicio o un cambio de componente) | "equipo" (datos y ficha).
public enum ObjetivoCorreccion
{
    Evento,
    Equipo,
}

// "resultado_herramienta" | "foto" | "captura" (RF-11).
public enum TipoEvidencia
{
    ResultadoHerramienta,
    Foto,
    Captura,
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
