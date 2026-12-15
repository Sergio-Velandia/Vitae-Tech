using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace VitaeTech.Api.Datos;

public static class ErroresBaseDatos
{
    /// <summary>True si el error viene de una restricción UNIQUE (código 23505 de PostgreSQL).</summary>
    public static bool EsViolacionUnica(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
