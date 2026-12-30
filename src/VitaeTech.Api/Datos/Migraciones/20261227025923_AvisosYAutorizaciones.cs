using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <summary>
    /// Fase 5: aviso de privacidad y autorizaciones (Ley 1581, RF-21). <c>aviso_publicado</c> guarda el texto exacto de cada versión, con
    /// su huella, y <c>autorizacion</c>, quién autorizó cuál. Las dos son inmutables.
    /// </summary>
    public partial class AvisosYAutorizaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "aviso_publicado",
                columns: table => new
                {
                    version = table.Column<int>(type: "integer", nullable: false),
                    edicion = table.Column<int>(type: "integer", nullable: false),
                    aviso = table.Column<string>(type: "text", nullable: false),
                    politica = table.Column<string>(type: "text", nullable: false),
                    responsable = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    huella = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    publicado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    pide_aceptar = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_aviso_publicado", x => x.version);
                    table.CheckConstraint("ck_aviso_publicado_huella", "huella = encode(sha256(convert_to(aviso || E'\\n' || politica, 'UTF8')), 'hex')");
                    table.CheckConstraint("ck_aviso_publicado_primero", "version > 1 OR pide_aceptar");
                    table.CheckConstraint("ck_aviso_publicado_version", "version >= 1 AND edicion >= 1");
                });

            migrationBuilder.CreateTable(
                name: "autorizacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_aviso = table.Column<int>(type: "integer", nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    medio = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_autorizacion", x => x.id);
                    table.CheckConstraint("ck_autorizacion_medio", "medio IN ('invitacion', 'al_entrar', 'declarada_por_tecnico')");
                    table.ForeignKey(
                        name: "fk_autorizacion_aviso_publicado_version_aviso",
                        column: x => x.version_aviso,
                        principalTable: "aviso_publicado",
                        principalColumn: "version",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_autorizacion_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_autorizacion_usuario_id_version_aviso_medio",
                table: "autorizacion",
                columns: new[] { "usuario_id", "version_aviso", "medio" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_autorizacion_version_aviso",
                table: "autorizacion",
                column: "version_aviso");

            migrationBuilder.Sql("""
                CREATE TRIGGER tg_aviso_publicado_inmutable BEFORE UPDATE OR DELETE ON aviso_publicado
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_autorizacion_inmutable BEFORE UPDATE OR DELETE ON autorizacion
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "autorizacion");

            migrationBuilder.DropTable(
                name: "aviso_publicado");
        }
    }
}
