using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class FichaTecnicaYTipoEquipo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // En la Fase 1 el tipo era texto libre. Se convierte a los valores del enum y, si queda alguno que no
            // es un equipo de cómputo (por ejemplo, una impresora), la migración falla con un mensaje claro en lugar
            // de perder el dato en silencio.
            migrationBuilder.Sql("""
                UPDATE equipo SET tipo = CASE lower(trim(tipo))
                    WHEN 'portátil' THEN 'portatil'
                    WHEN 'portatil' THEN 'portatil'
                    WHEN 'escritorio' THEN 'escritorio'
                    WHEN 'todo en uno' THEN 'todo_en_uno'
                    WHEN 'todo_en_uno' THEN 'todo_en_uno'
                    WHEN 'servidor' THEN 'servidor'
                    ELSE tipo END;

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM equipo WHERE tipo NOT IN ('escritorio', 'portatil', 'todo_en_uno', 'servidor')) THEN
                        RAISE EXCEPTION 'Hay equipos con un tipo que no es de cómputo (por ejemplo, impresoras). Cámbialos a escritorio, portatil, todo_en_uno o servidor antes de migrar. En desarrollo basta con recrear la base: docker compose down -v.';
                    END IF;
                END $$;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "tipo",
                table: "equipo",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "serial",
                table: "equipo",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<string>(
                name: "codigo_interno",
                table: "equipo",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ficha_tecnica",
                columns: table => new
                {
                    equipo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    procesador = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ram_gb = table.Column<int>(type: "integer", nullable: false),
                    almacenamiento_tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    almacenamiento_gb = table.Column<int>(type: "integer", nullable: false),
                    sistema_operativo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    version_so = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    uso_principal = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    asignado_a = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    fecha_compra = table.Column<DateOnly>(type: "date", nullable: true),
                    garantia_hasta = table.Column<DateOnly>(type: "date", nullable: true),
                    placa_base = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    grafica = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    fuente = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    red = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    perifericos = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    estado_fisico = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    software_principal = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    antivirus = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    licencias_al_dia = table.Column<bool>(type: "boolean", nullable: true),
                    ubicacion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    horario_uso = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ficha_tecnica", x => x.equipo_id);
                    table.CheckConstraint("ck_ficha_tecnica_almacenamiento_gb", "almacenamiento_gb > 0");
                    table.CheckConstraint("ck_ficha_tecnica_almacenamiento_tipo", "almacenamiento_tipo IN ('hdd', 'ssd', 'nvme', 'emmc', 'otro')");
                    table.CheckConstraint("ck_ficha_tecnica_estado_fisico", "estado_fisico IS NULL OR estado_fisico IN ('bueno', 'regular', 'malo')");
                    table.CheckConstraint("ck_ficha_tecnica_ram_gb", "ram_gb > 0");
                    table.ForeignKey(
                        name: "fk_ficha_tecnica_equipo_equipo_id",
                        column: x => x.equipo_id,
                        principalTable: "equipo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_equipo_serial_o_codigo_interno",
                table: "equipo",
                sql: "serial IS NOT NULL OR codigo_interno IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_equipo_tipo",
                table: "equipo",
                sql: "tipo IN ('escritorio', 'portatil', 'todo_en_uno', 'servidor')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Sin código interno, el serial vuelve a ser obligatorio: se conserva el código interno en su lugar.
            migrationBuilder.Sql("UPDATE equipo SET serial = COALESCE(serial, codigo_interno);");

            migrationBuilder.DropTable(
                name: "ficha_tecnica");

            migrationBuilder.DropCheckConstraint(
                name: "ck_equipo_serial_o_codigo_interno",
                table: "equipo");

            migrationBuilder.DropCheckConstraint(
                name: "ck_equipo_tipo",
                table: "equipo");

            migrationBuilder.DropColumn(
                name: "codigo_interno",
                table: "equipo");

            migrationBuilder.AlterColumn<string>(
                name: "tipo",
                table: "equipo",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<string>(
                name: "serial",
                table: "equipo",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);
        }
    }
}
