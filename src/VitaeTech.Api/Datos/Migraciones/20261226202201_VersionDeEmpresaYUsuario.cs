using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class VersionDeEmpresaYUsuario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // xmin es una columna de sistema de PostgreSQL: Npgsql no emite ningún ALTER, solo la usa como token de concurrencia.
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "usuario",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "empresa",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "xmin",
                table: "usuario");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "empresa");
        }
    }
}
