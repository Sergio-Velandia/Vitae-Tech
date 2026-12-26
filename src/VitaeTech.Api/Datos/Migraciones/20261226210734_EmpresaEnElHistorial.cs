using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <summary>
    /// Fase 5: cada evento y cada adjunto guarda la empresa que tenía el equipo cuando pasó. Lo que ya existe toma la empresa
    /// actual de su equipo: hasta ahora ningún equipo ha podido cambiar de empresa. La vista <c>servicio_resumen</c> también la
    /// trae, y dos triggers rechazan un registro con otra empresa.
    /// </summary>
    public partial class EmpresaEnElHistorial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "empresa_id",
                table: "evento",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "empresa_id",
                table: "adjunto",
                type: "uuid",
                nullable: true);

            // Las dos tablas son inmutables: sus triggers se apagan solo para llenar la columna nueva, dentro de la transacción de
            // la migración.
            migrationBuilder.Sql("""
                ALTER TABLE evento DISABLE TRIGGER tg_evento_inmutable;
                UPDATE evento SET empresa_id = equipo.empresa_id FROM equipo WHERE equipo.id = evento.equipo_id;
                ALTER TABLE evento ENABLE TRIGGER tg_evento_inmutable;

                ALTER TABLE adjunto DISABLE TRIGGER tg_adjunto_inmutable;
                UPDATE adjunto SET empresa_id = equipo.empresa_id FROM equipo WHERE equipo.id = adjunto.equipo_id;
                ALTER TABLE adjunto ENABLE TRIGGER tg_adjunto_inmutable;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "empresa_id",
                table: "evento",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "empresa_id",
                table: "adjunto",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_evento_empresa_id",
                table: "evento",
                column: "empresa_id");

            migrationBuilder.CreateIndex(
                name: "ix_adjunto_empresa_id",
                table: "adjunto",
                column: "empresa_id");

            migrationBuilder.AddForeignKey(
                name: "fk_adjunto_empresas_empresa_id",
                table: "adjunto",
                column: "empresa_id",
                principalTable: "empresa",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_evento_empresa_empresa_id",
                table: "evento",
                column: "empresa_id",
                principalTable: "empresa",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Se comprueban al confirmar, cuando ya están el equipo, la corrección y la evidencia. FOR SHARE espera a quien esté
            // cambiando el equipo de empresa en ese momento.
            migrationBuilder.Sql("""
                CREATE FUNCTION vitae_validar_empresa_evento() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE
                    esperada uuid;
                BEGIN
                    SELECT empresa_id INTO esperada FROM equipo WHERE id = NEW.equipo_id FOR SHARE;
                    IF NEW.tipo = 'correccion' THEN
                        esperada := COALESCE(
                            (SELECT corregido.empresa_id
                               FROM correccion c
                               JOIN evento corregido ON corregido.id = c.evento_corregido_id
                              WHERE c.evento_id = NEW.id),
                            esperada);
                    END IF;
                    IF NEW.empresa_id IS DISTINCT FROM esperada THEN
                        RAISE EXCEPTION 'El evento % debe ser de la empresa que tiene el equipo o, si es una corrección, de la del registro que corrige.', NEW.id
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'evento_empresa';
                    END IF;
                    RETURN NULL;
                END;
                $$;
                CREATE CONSTRAINT TRIGGER tg_evento_empresa AFTER INSERT ON evento
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION vitae_validar_empresa_evento();

                CREATE FUNCTION vitae_validar_empresa_adjunto() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE
                    esperada uuid;
                BEGIN
                    SELECT servicio.empresa_id INTO esperada
                      FROM evidencia
                      JOIN evento servicio ON servicio.id = evidencia.servicio_id
                     WHERE evidencia.adjunto_id = NEW.id;
                    IF esperada IS NULL THEN
                        SELECT empresa_id INTO esperada FROM equipo WHERE id = NEW.equipo_id FOR SHARE;
                    END IF;
                    IF NEW.empresa_id IS DISTINCT FROM esperada THEN
                        RAISE EXCEPTION 'El adjunto % debe ser de la empresa del servicio que documenta o de la que tiene el equipo.', NEW.id
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'adjunto_empresa';
                    END IF;
                    RETURN NULL;
                END;
                $$;
                CREATE CONSTRAINT TRIGGER tg_adjunto_empresa AFTER INSERT ON adjunto
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION vitae_validar_empresa_adjunto();
                """);

            // La misma vista de BusquedaYUltimoServicio, con la empresa al final.
            migrationBuilder.Sql("""
                CREATE OR REPLACE VIEW servicio_resumen AS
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
                           en.fecha) END AS entrega,
                       ev.empresa_id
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
            // Una vista no puede perder una columna con CREATE OR REPLACE: se crea de nuevo como estaba.
            migrationBuilder.Sql("""
                DROP VIEW servicio_resumen;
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

                DROP TRIGGER tg_evento_empresa ON evento;
                DROP FUNCTION vitae_validar_empresa_evento();
                DROP TRIGGER tg_adjunto_empresa ON adjunto;
                DROP FUNCTION vitae_validar_empresa_adjunto();
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_adjunto_empresas_empresa_id",
                table: "adjunto");

            migrationBuilder.DropForeignKey(
                name: "fk_evento_empresa_empresa_id",
                table: "evento");

            migrationBuilder.DropIndex(
                name: "ix_evento_empresa_id",
                table: "evento");

            migrationBuilder.DropIndex(
                name: "ix_adjunto_empresa_id",
                table: "adjunto");

            migrationBuilder.DropColumn(
                name: "empresa_id",
                table: "evento");

            migrationBuilder.DropColumn(
                name: "empresa_id",
                table: "adjunto");
        }
    }
}
