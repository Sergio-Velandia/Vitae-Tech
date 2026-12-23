using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <summary>
    /// Fase 4: la extensión unaccent, para buscar sin distinguir tildes, y la vista <c>servicio_resumen</c>: una fila por
    /// servicio con su última etapa y sus fechas vigentes (la de su última corrección o la de registro).
    /// </summary>
    public partial class BusquedaYUltimoServicio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,");

            migrationBuilder.Sql("""
                CREATE VIEW servicio_resumen AS
                SELECT s.evento_id AS servicio_id,
                       ev.equipo_id,
                       s.numero_orden,
                       CASE WHEN en.id IS NOT NULL THEN 'entrega'
                            WHEN tr.id IS NOT NULL THEN 'tratamiento'
                            WHEN di.id IS NOT NULL THEN 'diagnostico'
                            ELSE 'ingreso' END AS etapa,
                       vitae_fecha_vigente(s.evento_id) AS ingreso,
                       CASE WHEN en.id IS NOT NULL THEN COALESCE(
                           (SELECT (c.version_nueva ->> 'fecha')::timestamptz
                              FROM correccion c
                              JOIN evento ce ON ce.id = c.evento_id
                             WHERE c.evento_corregido_id = s.evento_id
                               AND c.version_nueva ->> 'etapa' = 'entrega'
                               AND c.version_nueva ->> 'fecha' IS NOT NULL
                             ORDER BY ce.fecha DESC, ce.id DESC
                             LIMIT 1),
                           en.fecha) END AS entrega
                  FROM servicio s
                  JOIN evento ev ON ev.id = s.evento_id
                  LEFT JOIN etapa_servicio di ON di.servicio_id = s.evento_id AND di.etapa = 'diagnostico'
                  LEFT JOIN etapa_servicio tr ON tr.servicio_id = s.evento_id AND tr.etapa = 'tratamiento'
                  LEFT JOIN etapa_servicio en ON en.servicio_id = s.evento_id AND en.etapa = 'entrega';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW servicio_resumen;");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");
        }
    }
}
