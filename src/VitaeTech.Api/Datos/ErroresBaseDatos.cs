using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace VitaeTech.Api.Datos;

public static class ErroresBaseDatos
{
    /// <summary>True si el error viene de una restricción UNIQUE (código 23505 de PostgreSQL).</summary>
    public static bool EsViolacionUnica(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    /// <summary>
    /// True si el error, o alguno de sus errores internos, viene de la restricción o del trigger llamado
    /// <paramref name="nombre"/>. Los triggers diferidos fallan al confirmar la transacción y su error puede llegar solo,
    /// sin envolver en una DbUpdateException.
    /// </summary>
    public static bool EsRestriccion(this Exception ex, string nombre)
    {
        for (Exception? actual = ex; actual is not null; actual = actual.InnerException)
        {
            if (actual is PostgresException postgres && postgres.ConstraintName == nombre)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Nombres de las restricciones que la API traduce a una respuesta propia.</summary>
public static class NombresRestriccion
{
    /// <summary>Trigger: un equipo tiene como máximo un servicio sin entregar.</summary>
    public const string UnServicioAbierto = "un_servicio_abierto";

    /// <summary>Índice único: una fila por etapa en cada servicio.</summary>
    public const string EtapaUnica = "ix_etapa_servicio_servicio_id_etapa";

    /// <summary>Índice único: un número de versión por evento en la parte interna.</summary>
    public const string VersionInternaUnica = "ix_evento_interno_evento_id_version";
}
