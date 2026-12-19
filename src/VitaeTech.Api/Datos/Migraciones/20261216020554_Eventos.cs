using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Eventos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_equipo_estado",
                table: "equipo");

            // xmin es una columna de sistema de PostgreSQL: Npgsql no emite este ALTER, solo la usa como token de concurrencia.
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "equipo",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateTable(
                name: "evento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    equipo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rol_autor = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    version_anterior = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_evento", x => x.id);
                    table.CheckConstraint("ck_evento_motivo", "tipo NOT IN ('rechazo', 'baja') OR (motivo IS NOT NULL AND length(btrim(motivo)) > 0)");
                    table.CheckConstraint("ck_evento_rol_autor", "rol_autor IN ('admin', 'cliente')");
                    table.CheckConstraint("ck_evento_tipo", "tipo IN ('alta', 'confirmacion', 'rechazo', 'baja')");
                    table.ForeignKey(
                        name: "fk_evento_equipo_equipo_id",
                        column: x => x.equipo_id,
                        principalTable: "equipo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_evento_usuarios_autor_id",
                        column: x => x.autor_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_equipo_estado",
                table: "equipo",
                sql: "estado IN ('pendiente', 'activo', 'de_baja', 'rechazado')");

            migrationBuilder.CreateIndex(
                name: "ix_evento_autor_id",
                table: "evento",
                column: "autor_id");

            migrationBuilder.CreateIndex(
                name: "ix_evento_equipo_id_fecha",
                table: "evento",
                columns: new[] { "equipo_id", "fecha" });

            // Línea de vida de los equipos que ya existían: su alta, y la baja de los que ya estaban de baja.
            // De esas bajas no se guardó ni el motivo ni el autor; el texto lo dice para no inventar datos.
            migrationBuilder.Sql("""
                INSERT INTO evento (id, equipo_id, tipo, fecha, autor_id, rol_autor)
                SELECT gen_random_uuid(), e.id, 'alta', e.registrado_en, e.registrado_por, u.rol
                FROM equipo e JOIN usuario u ON u.id = e.registrado_por;

                INSERT INTO evento (id, equipo_id, tipo, fecha, autor_id, rol_autor, motivo)
                SELECT gen_random_uuid(), e.id, 'baja', now(), e.registrado_por, u.rol,
                       'Baja registrada antes de que existieran los eventos: no se guardó el motivo ni quién la hizo.'
                FROM equipo e JOIN usuario u ON u.id = e.registrado_por
                WHERE e.estado = 'de_baja';
                """);

            // RNF-03 también en la base: el historial no se reescribe y ningún equipo ni ficha se borra,
            // aunque alguien se salte la API.
            migrationBuilder.Sql("""
                CREATE FUNCTION vitae_rechazar_cambio() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Vitae Tech no permite % en la tabla %: el historial de los equipos se conserva completo.',
                        TG_OP, TG_TABLE_NAME
                        USING ERRCODE = 'restrict_violation';
                END;
                $$;

                CREATE TRIGGER tg_evento_inmutable BEFORE UPDATE OR DELETE ON evento
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_equipo_sin_borrado BEFORE DELETE ON equipo
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_ficha_tecnica_sin_borrado BEFORE DELETE ON ficha_tecnica
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tg_ficha_tecnica_sin_borrado ON ficha_tecnica;
                DROP TRIGGER tg_equipo_sin_borrado ON equipo;
                DROP TRIGGER tg_evento_inmutable ON evento;
                DROP FUNCTION vitae_rechazar_cambio();
                """);

            // Antes de esta migración no existía "rechazado": lo más cercano es "de_baja" (fuera de servicio).
            migrationBuilder.Sql("UPDATE equipo SET estado = 'de_baja' WHERE estado = 'rechazado';");

            migrationBuilder.DropTable(
                name: "evento");

            migrationBuilder.DropCheckConstraint(
                name: "ck_equipo_estado",
                table: "equipo");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "equipo");

            migrationBuilder.AddCheckConstraint(
                name: "ck_equipo_estado",
                table: "equipo",
                sql: "estado IN ('pendiente', 'activo', 'de_baja')");
        }
    }
}
