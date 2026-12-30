using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <summary>
    /// Fase 5: traslado de un equipo a otra empresa (RF-20). Lo que ve la empresa nueva va en <c>traslado</c> y lo que solo ve el
    /// técnico, en <c>traslado_reservado</c>; las dos son inmutables. La vista <c>pieza_movida</c> dice qué cambios y
    /// correcciones son también de otro equipo, y <c>vitae_fecha_vigente</c> acepta hasta cuándo mirar, para armar el historial
    /// como estaba un día.
    /// </summary>
    public partial class Traslado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_evento_tipo",
                table: "evento");

            migrationBuilder.CreateTable(
                name: "traslado",
                columns: table => new
                {
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    diagnostico = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_traslado", x => x.evento_id);
                    table.CheckConstraint("ck_traslado_diagnostico", "btrim(diagnostico) <> ''");
                    table.ForeignKey(
                        name: "fk_traslado_eventos_evento_id",
                        column: x => x.evento_id,
                        principalTable: "evento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "traslado_reservado",
                columns: table => new
                {
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_destino_id = table.Column<Guid>(type: "uuid", nullable: false),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    datos_anteriores = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_traslado_reservado", x => x.evento_id);
                    table.CheckConstraint("ck_traslado_reservado_empresas", "empresa_origen_id <> empresa_destino_id");
                    table.CheckConstraint("ck_traslado_reservado_motivo", "btrim(motivo) <> ''");
                    table.ForeignKey(
                        name: "fk_traslado_reservado_empresa_empresa_destino_id",
                        column: x => x.empresa_destino_id,
                        principalTable: "empresa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_traslado_reservado_empresa_empresa_origen_id",
                        column: x => x.empresa_origen_id,
                        principalTable: "empresa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_traslado_reservado_eventos_evento_id",
                        column: x => x.evento_id,
                        principalTable: "evento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_evento_tipo",
                table: "evento",
                sql: "tipo IN ('alta', 'confirmacion', 'rechazo', 'baja', 'servicio', 'cambio_componente', 'correccion', 'traslado')");

            migrationBuilder.CreateIndex(
                name: "ix_traslado_reservado_empresa_destino_id",
                table: "traslado_reservado",
                column: "empresa_destino_id");

            migrationBuilder.CreateIndex(
                name: "ix_traslado_reservado_empresa_origen_id",
                table: "traslado_reservado",
                column: "empresa_origen_id");

            migrationBuilder.Sql("""
                CREATE TRIGGER tg_traslado_inmutable BEFORE UPDATE OR DELETE ON traslado
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_traslado_reservado_inmutable BEFORE UPDATE OR DELETE ON traslado_reservado
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_traslado_tipo_evento BEFORE INSERT ON traslado
                    FOR EACH ROW EXECUTE FUNCTION vitae_exigir_tipo_evento('traslado');
                CREATE TRIGGER tg_traslado_reservado_tipo_evento BEFORE INSERT ON traslado_reservado
                    FOR EACH ROW EXECUTE FUNCTION vitae_exigir_tipo_evento('traslado');
                """);

            migrationBuilder.Sql("""
                CREATE VIEW pieza_movida AS
                WITH movida AS (
                    SELECT c.evento_id, c.equipo_origen_id AS equipo_id FROM cambio_componente c WHERE c.equipo_origen_id IS NOT NULL
                    UNION
                    SELECT c.evento_id, c.equipo_destino_id FROM cambio_componente c WHERE c.equipo_destino_id IS NOT NULL
                )
                SELECT m.evento_id, m.equipo_id, e.empresa_id
                  FROM movida m
                  JOIN evento e ON e.id = m.evento_id
                UNION ALL
                SELECT c.evento_id, m.equipo_id, e.empresa_id
                  FROM correccion c
                  JOIN movida m ON m.evento_id = c.evento_corregido_id
                  JOIN evento e ON e.id = c.evento_id;
                """);

            // La de un argumento la usa la vista servicio_resumen: sigue igual, sin límite.
            migrationBuilder.Sql("""
                CREATE FUNCTION vitae_fecha_vigente(id_evento uuid, hasta timestamptz) RETURNS timestamptz LANGUAGE sql STABLE AS $$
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
                            AND (hasta IS NULL OR ce.fecha <= hasta)
                          ORDER BY ce.fecha DESC, ce.id DESC
                          LIMIT 1),
                        ev.fecha)
                      FROM evento ev
                     WHERE ev.id = id_evento;
                $$;
                CREATE OR REPLACE FUNCTION vitae_fecha_vigente(id_evento uuid) RETURNS timestamptz LANGUAGE sql STABLE AS $$
                    SELECT vitae_fecha_vigente(id_evento, NULL::timestamptz);
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Si ya hay un traslado, volver a poner la restricción del tipo falla y no se deshace nada: así no se pierde.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION vitae_fecha_vigente(id_evento uuid) RETURNS timestamptz LANGUAGE sql STABLE AS $$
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
                DROP FUNCTION vitae_fecha_vigente(uuid, timestamptz);
                DROP VIEW pieza_movida;
                """);

            migrationBuilder.DropTable(
                name: "traslado");

            migrationBuilder.DropTable(
                name: "traslado_reservado");

            migrationBuilder.DropCheckConstraint(
                name: "ck_evento_tipo",
                table: "evento");

            migrationBuilder.AddCheckConstraint(
                name: "ck_evento_tipo",
                table: "evento",
                sql: "tipo IN ('alta', 'confirmacion', 'rechazo', 'baja', 'servicio', 'cambio_componente', 'correccion')");
        }
    }
}
