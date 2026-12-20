using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <summary>
    /// Fase 3, correcciones (RF-13): PostgreSQL exige que una corrección de evento apunte a un servicio o a un cambio de
    /// componente del mismo equipo. Además saca "asignado a" de las versiones que guardaron las confirmaciones de la
    /// Fase 2: es un dato personal y las versiones son inmutables (Ley 1581; ver docs/decisiones.md).
    /// </summary>
    public partial class CorreccionesYPrivacidad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE FUNCTION vitae_validar_correccion() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE
                    equipo_correccion uuid;
                    equipo_corregido uuid;
                    tipo_corregido text;
                BEGIN
                    IF NEW.objetivo <> 'evento' THEN
                        RETURN NEW;
                    END IF;
                    SELECT equipo_id INTO equipo_correccion FROM evento WHERE id = NEW.evento_id;
                    SELECT equipo_id, tipo INTO equipo_corregido, tipo_corregido FROM evento WHERE id = NEW.evento_corregido_id;
                    IF tipo_corregido IS NULL OR tipo_corregido NOT IN ('servicio', 'cambio_componente')
                       OR equipo_corregido IS DISTINCT FROM equipo_correccion THEN
                        RAISE EXCEPTION 'La corrección % solo puede corregir un servicio o un cambio de componente de su mismo equipo.', NEW.evento_id
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'correccion_valida';
                    END IF;
                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER tg_correccion_valida BEFORE INSERT ON correccion
                    FOR EACH ROW EXECUTE FUNCTION vitae_validar_correccion();

                -- Los eventos son inmutables: el trigger se apaga solo durante esta limpieza, dentro de la transacción
                -- de la migración.
                ALTER TABLE evento DISABLE TRIGGER tg_evento_inmutable;
                UPDATE evento
                   SET version_anterior = version_anterior #- '{ficha,asignadoA}'
                 WHERE tipo = 'confirmacion'
                   AND version_anterior -> 'ficha' -> 'asignadoA' IS NOT NULL;
                ALTER TABLE evento ENABLE TRIGGER tg_evento_inmutable;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // La limpieza de "asignado a" no se deshace: ese dato no se vuelve a guardar en las versiones.
            migrationBuilder.Sql("""
                DROP TRIGGER tg_correccion_valida ON correccion;
                DROP FUNCTION vitae_validar_correccion();
                """);
        }
    }
}
