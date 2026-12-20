using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <summary>
    /// Fase 3: las fechas de las etapas se pueden corregir. <c>vitae_fecha_vigente(evento)</c> da la fecha con la que se
    /// muestra y se ordena un evento: la de la última corrección de la etapa que lo fecha (Ingreso para un servicio,
    /// Tratamiento para un cambio de componente) o, si no hay, la de registro. El registro original no cambia.
    /// </summary>
    public partial class FechasCorregidas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE FUNCTION vitae_fecha_vigente(id_evento uuid) RETURNS timestamptz LANGUAGE sql STABLE AS $$
                    SELECT COALESCE(
                        (SELECT (c.version_nueva ->> 'fecha')::timestamptz
                           FROM correccion c
                           JOIN evento ce ON ce.id = c.evento_id
                          WHERE c.evento_corregido_id = CASE ev.tipo
                                    WHEN 'servicio' THEN ev.id
                                    WHEN 'cambio_componente' THEN (SELECT cc.servicio_id FROM cambio_componente cc WHERE cc.evento_id = ev.id)
                                END
                            AND c.version_nueva ->> 'etapa' = CASE ev.tipo WHEN 'servicio' THEN 'ingreso' ELSE 'tratamiento' END
                            AND c.version_nueva -> 'fecha' IS NOT NULL
                          ORDER BY ce.fecha DESC, ce.id DESC
                          LIMIT 1),
                        ev.fecha)
                      FROM evento ev
                     WHERE ev.id = id_evento;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION vitae_fecha_vigente(uuid);");
        }
    }
}
