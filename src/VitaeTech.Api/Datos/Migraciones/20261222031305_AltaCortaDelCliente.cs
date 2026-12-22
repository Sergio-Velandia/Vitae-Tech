using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class AltaCortaDelCliente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_equipo_serial_o_codigo_interno",
                table: "equipo");

            migrationBuilder.AddColumn<string>(
                name: "que_le_pasa",
                table: "evento",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_equipo_serial_o_codigo_interno",
                table: "equipo",
                sql: "estado <> 'activo' OR serial IS NOT NULL OR codigo_interno IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_equipo_serial_o_codigo_interno",
                table: "equipo");

            migrationBuilder.DropColumn(
                name: "que_le_pasa",
                table: "evento");

            migrationBuilder.AddCheckConstraint(
                name: "ck_equipo_serial_o_codigo_interno",
                table: "equipo",
                sql: "serial IS NOT NULL OR codigo_interno IS NOT NULL");
        }
    }
}
