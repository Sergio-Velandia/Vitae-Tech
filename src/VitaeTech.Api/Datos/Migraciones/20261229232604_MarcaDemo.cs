using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <summary>
    /// Fase 5: la demo pública se reinicia sola (RF-22), y eso obliga a proteger las bases que no son la demo. PostgreSQL rechaza vaciar
    /// cualquier tabla (<c>TRUNCATE</c>, que los triggers del historial no cubrían) si la base no tiene la marca de demo y un nombre que
    /// termine en "_demo". Y la marca solo se puede poner en una base sin personas ni empresas. En una base real la tabla queda vacía.
    /// </summary>
    public partial class MarcaDemo : Migration
    {
        /// <summary>Todas las tablas con datos, menos la marca. HistorialModeloTests falla si a una le falta el trigger.</summary>
        private static readonly string[] _tablas =
        [
            "adjunto", "autorizacion", "aviso_publicado", "cambio_componente", "correccion", "correccion_dato_personal", "empresa", "equipo",
            "etapa_servicio", "evento", "evento_interno", "evidencia", "ficha_tecnica", "invitacion", "membresia", "refresh_token", "servicio",
            "supresion", "supresion_registro", "traslado", "traslado_reservado", "usuario",
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "marca_demo",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    marcada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reiniciada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_marca_demo", x => x.id);
                    table.CheckConstraint("ck_marca_demo_unica", "id = 1");
                });

            migrationBuilder.Sql("""
                CREATE FUNCTION vitae_marcar_demo() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF right(current_database(), 5) <> '_demo' THEN
                        RAISE EXCEPTION 'Vitae Tech no permite marcar esta base como demo: su nombre no termina en "_demo".'
                            USING ERRCODE = 'integrity_constraint_violation';
                    END IF;

                    -- Nadie puede registrar a una persona o una empresa mientras se comprueba.
                    LOCK TABLE usuario, empresa IN SHARE MODE;
                    IF EXISTS (SELECT FROM usuario) OR EXISTS (SELECT FROM empresa) THEN
                        RAISE EXCEPTION 'Vitae Tech no permite marcar esta base como demo: ya tiene datos.'
                            USING ERRCODE = 'integrity_constraint_violation';
                    END IF;
                    RETURN NEW;
                END $$;

                CREATE TRIGGER marca_demo_solo_vacia BEFORE INSERT ON marca_demo
                    FOR EACH ROW EXECUTE FUNCTION vitae_marcar_demo();

                CREATE FUNCTION vitae_solo_vaciar_demo() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF right(current_database(), 5) <> '_demo' OR NOT EXISTS (SELECT FROM marca_demo) THEN
                        RAISE EXCEPTION 'Vitae Tech no permite vaciar la tabla %: esta base no es la de la demo.', TG_TABLE_NAME
                            USING ERRCODE = 'integrity_constraint_violation';
                    END IF;
                    RETURN NULL;
                END $$;
                """);

            foreach (var tabla in _tablas)
            {
                migrationBuilder.Sql($"CREATE TRIGGER {tabla}_solo_vaciar_demo BEFORE TRUNCATE ON {tabla} FOR EACH STATEMENT EXECUTE FUNCTION vitae_solo_vaciar_demo();");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var tabla in _tablas)
            {
                migrationBuilder.Sql($"DROP TRIGGER {tabla}_solo_vaciar_demo ON {tabla};");
            }

            migrationBuilder.Sql("DROP FUNCTION vitae_solo_vaciar_demo();");

            migrationBuilder.DropTable(
                name: "marca_demo");

            migrationBuilder.Sql("DROP FUNCTION vitae_marcar_demo();");
        }
    }
}
