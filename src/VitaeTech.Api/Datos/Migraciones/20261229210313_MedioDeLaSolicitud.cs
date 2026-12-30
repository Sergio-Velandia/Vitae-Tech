using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <summary>
    /// El motivo de una solicitud de borrado deja de ser un texto y pasa a ser cómo llegó, de una lista: en un texto cabe el nombre de la
    /// persona, y la constancia lo guardaría para siempre. <b>Los motivos escritos se pierden, a propósito.</b> Cada uno pasa a la opción que
    /// nombra (correo, teléfono, en persona) y, si no nombra ninguna, a "otro medio".
    /// </summary>
    public partial class MedioDeLaSolicitud : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tg_supresion_tachado ON supresion;
                DROP TRIGGER tg_supresion_cambio ON supresion;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_supresion_motivo",
                table: "supresion");

            // En un solo ALTER y no en una columna nueva: así PostgreSQL escribe la tabla otra vez y el texto viejo tampoco queda en su
            // archivo. Con DROP COLUMN seguiría ahí, aunque ninguna consulta lo muestre.
            migrationBuilder.Sql("""
                ALTER TABLE supresion ALTER COLUMN motivo TYPE character varying(20) USING CASE
                    WHEN motivo ~* '\mcorreo|\me-?mail' THEN 'correo'
                    WHEN motivo ~* '\mtel[eé]fono|\mllam' THEN 'telefono'
                    WHEN motivo ~* 'en persona|personalmente' THEN 'en_persona'
                    ELSE 'otro_medio' END;
                """);

            migrationBuilder.RenameColumn(
                name: "motivo",
                table: "supresion",
                newName: "medio");

            migrationBuilder.AddCheckConstraint(
                name: "ck_supresion_medio",
                table: "supresion",
                sql: "medio IN ('correo', 'telefono', 'en_persona', 'otro_medio')");

            // Ya no hay nada que tachar en la solicitud, así que esta regla vale siempre, también a mitad de un borrado.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION vitae_cambiar_supresion() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF OLD.atendida_en IS NOT NULL
                        OR (OLD.usuario_id IS NOT NULL AND NEW.usuario_id IS DISTINCT FROM OLD.usuario_id)
                        OR (NEW.id, NEW.solicitada_en, NEW.limite, NEW.medio, NEW.registrada_por, NEW.registrada_en)
                            IS DISTINCT FROM (OLD.id, OLD.solicitada_en, OLD.limite, OLD.medio, OLD.registrada_por, OLD.registrada_en)
                    THEN
                        RAISE EXCEPTION 'Vitae Tech no permite este cambio en la tabla %: es la constancia de un borrado.', TG_TABLE_NAME
                            USING ERRCODE = 'restrict_violation';
                    END IF;
                    RETURN NEW;
                END;
                $$;
                CREATE TRIGGER tg_supresion_cambio BEFORE UPDATE ON supresion
                    FOR EACH ROW EXECUTE FUNCTION vitae_cambiar_supresion();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Los textos no vuelven: queda el nombre de la opción.
            migrationBuilder.DropCheckConstraint(
                name: "ck_supresion_medio",
                table: "supresion");

            migrationBuilder.RenameColumn(
                name: "medio",
                table: "supresion",
                newName: "motivo");

            migrationBuilder.Sql("""
                DROP TRIGGER tg_supresion_cambio ON supresion;
                ALTER TABLE supresion ALTER COLUMN motivo TYPE text;
                CREATE OR REPLACE FUNCTION vitae_cambiar_supresion() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF OLD.atendida_en IS NOT NULL
                        OR (OLD.usuario_id IS NOT NULL AND NEW.usuario_id IS DISTINCT FROM OLD.usuario_id)
                        OR (NEW.id, NEW.solicitada_en, NEW.limite, NEW.registrada_por, NEW.registrada_en)
                            IS DISTINCT FROM (OLD.id, OLD.solicitada_en, OLD.limite, OLD.registrada_por, OLD.registrada_en)
                    THEN
                        RAISE EXCEPTION 'Vitae Tech no permite este cambio en la tabla %: es la constancia de un borrado.', TG_TABLE_NAME
                            USING ERRCODE = 'restrict_violation';
                    END IF;
                    RETURN NEW;
                END;
                $$;
                CREATE TRIGGER tg_supresion_tachado BEFORE UPDATE ON supresion
                    FOR EACH ROW WHEN (vitae_en_supresion()) EXECUTE FUNCTION vitae_solo_tachar(motivo);
                CREATE TRIGGER tg_supresion_cambio BEFORE UPDATE ON supresion
                    FOR EACH ROW WHEN (NOT vitae_en_supresion()) EXECUTE FUNCTION vitae_cambiar_supresion();
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_supresion_motivo",
                table: "supresion",
                sql: "btrim(motivo) <> ''");
        }
    }
}
