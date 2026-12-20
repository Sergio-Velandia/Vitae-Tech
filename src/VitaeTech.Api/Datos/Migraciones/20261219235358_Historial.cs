using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Historial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_evento_tipo",
                table: "evento");

            migrationBuilder.CreateSequence(
                name: "servicio_numero_orden_seq");

            migrationBuilder.AddColumn<Guid>(
                name: "foto_adjunto_id",
                table: "ficha_tecnica",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "adjunto",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    equipo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_contenido = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    codificacion = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    tamano_original = table.Column<int>(type: "integer", nullable: false),
                    tamano_guardado = table.Column<int>(type: "integer", nullable: false),
                    sha256 = table.Column<byte[]>(type: "bytea", nullable: false),
                    contenido = table.Column<byte[]>(type: "bytea", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_adjunto", x => x.id);
                    table.CheckConstraint("ck_adjunto_codificacion", "codificacion IS NULL OR (codificacion = 'br' AND tipo_contenido = 'text/plain')");
                    table.CheckConstraint("ck_adjunto_sha256", "octet_length(sha256) = 32");
                    table.CheckConstraint("ck_adjunto_tamano", "tamano_original > 0 AND tamano_guardado = octet_length(contenido)");
                    table.CheckConstraint("ck_adjunto_tipo_contenido", "tipo_contenido IN ('image/jpeg', 'image/png', 'application/pdf', 'text/plain')");
                    table.ForeignKey(
                        name: "fk_adjunto_equipos_equipo_id",
                        column: x => x.equipo_id,
                        principalTable: "equipo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_adjunto_usuarios_autor_id",
                        column: x => x.autor_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "correccion",
                columns: table => new
                {
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    objetivo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    evento_corregido_id = table.Column<Guid>(type: "uuid", nullable: true),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    version_anterior = table.Column<string>(type: "jsonb", nullable: false),
                    version_nueva = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_correccion", x => x.evento_id);
                    table.CheckConstraint("ck_correccion_evento_corregido", "(objetivo = 'evento') = (evento_corregido_id IS NOT NULL)");
                    table.CheckConstraint("ck_correccion_motivo", "btrim(motivo) <> ''");
                    table.CheckConstraint("ck_correccion_objetivo", "objetivo IN ('evento', 'equipo')");
                    table.ForeignKey(
                        name: "fk_correccion_eventos_evento_corregido_id",
                        column: x => x.evento_corregido_id,
                        principalTable: "evento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_correccion_eventos_evento_id",
                        column: x => x.evento_id,
                        principalTable: "evento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "evento_interno",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    notas = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    precio = table.Column<long>(type: "bigint", nullable: true),
                    minutos_invertidos = table.Column<int>(type: "integer", nullable: true),
                    motivo_cambio = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_evento_interno", x => x.id);
                    table.CheckConstraint("ck_evento_interno_con_datos", "notas IS NOT NULL OR precio IS NOT NULL OR minutos_invertidos IS NOT NULL");
                    table.CheckConstraint("ck_evento_interno_minutos", "minutos_invertidos IS NULL OR minutos_invertidos >= 0");
                    table.CheckConstraint("ck_evento_interno_motivo_cambio", "version = 1 OR (motivo_cambio IS NOT NULL AND btrim(motivo_cambio) <> '')");
                    table.CheckConstraint("ck_evento_interno_precio", "precio IS NULL OR precio >= 0");
                    table.CheckConstraint("ck_evento_interno_textos", "(notas IS NULL OR btrim(notas) <> '')");
                    table.CheckConstraint("ck_evento_interno_version", "version >= 1");
                    table.ForeignKey(
                        name: "fk_evento_interno_evento_evento_id",
                        column: x => x.evento_id,
                        principalTable: "evento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_evento_interno_usuarios_autor_id",
                        column: x => x.autor_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "servicio",
                columns: table => new
                {
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero_orden = table.Column<long>(type: "bigint", nullable: false, defaultValueSql: "nextval('servicio_numero_orden_seq')"),
                    lo_que_busca_cliente = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_servicio", x => x.evento_id);
                    table.CheckConstraint("ck_servicio_lo_que_busca_cliente", "btrim(lo_que_busca_cliente) <> ''");
                    table.ForeignKey(
                        name: "fk_servicio_eventos_evento_id",
                        column: x => x.evento_id,
                        principalTable: "evento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "correccion_dato_personal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    correccion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    campo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    valor_anterior = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    valor_nuevo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_correccion_dato_personal", x => x.id);
                    table.CheckConstraint("ck_correccion_dato_personal_campo", "campo IN ('asignado_a')");
                    table.ForeignKey(
                        name: "fk_correccion_dato_personal_correccion_correccion_id",
                        column: x => x.correccion_id,
                        principalTable: "correccion",
                        principalColumn: "evento_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cambio_componente",
                columns: table => new
                {
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    servicio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    clase = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    componente = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    antes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    despues = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    campo_ficha = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    equipo_origen_id = table.Column<Guid>(type: "uuid", nullable: true),
                    equipo_destino_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cambio_componente", x => x.evento_id);
                    table.CheckConstraint("ck_cambio_componente_antes_o_despues", "antes IS NOT NULL OR despues IS NOT NULL");
                    table.CheckConstraint("ck_cambio_componente_campo_ficha", "campo_ficha IS NULL OR campo_ficha IN ('procesador', 'ram_gb', 'almacenamiento_tipo', 'almacenamiento_gb', 'sistema_operativo', 'version_so', 'placa_base', 'grafica', 'fuente', 'red', 'perifericos', 'software_principal', 'antivirus')");
                    table.CheckConstraint("ck_cambio_componente_clase", "clase IN ('hardware', 'software')");
                    table.CheckConstraint("ck_cambio_componente_textos", "btrim(componente) <> '' AND (antes IS NULL OR btrim(antes) <> '') AND (despues IS NULL OR btrim(despues) <> '')");
                    table.ForeignKey(
                        name: "fk_cambio_componente_equipos_equipo_destino_id",
                        column: x => x.equipo_destino_id,
                        principalTable: "equipo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cambio_componente_equipos_equipo_origen_id",
                        column: x => x.equipo_origen_id,
                        principalTable: "equipo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cambio_componente_eventos_evento_id",
                        column: x => x.evento_id,
                        principalTable: "evento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cambio_componente_servicio_servicio_id",
                        column: x => x.servicio_id,
                        principalTable: "servicio",
                        principalColumn: "evento_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "etapa_servicio",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    servicio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    etapa = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    diagnostico = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    solucion_propuesta = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    lo_que_se_hizo = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    motivo = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    observacion = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_etapa_servicio", x => x.id);
                    table.CheckConstraint("ck_etapa_servicio_campos", "(etapa = 'diagnostico') = (diagnostico IS NOT NULL) AND (etapa = 'diagnostico') = (solucion_propuesta IS NOT NULL) AND (etapa = 'tratamiento') = (lo_que_se_hizo IS NOT NULL) AND (etapa = 'tratamiento') = (motivo IS NOT NULL)");
                    table.CheckConstraint("ck_etapa_servicio_etapa", "etapa IN ('ingreso', 'diagnostico', 'tratamiento', 'entrega')");
                    table.CheckConstraint("ck_etapa_servicio_textos", "(diagnostico IS NULL OR btrim(diagnostico) <> '') AND (solucion_propuesta IS NULL OR btrim(solucion_propuesta) <> '') AND (lo_que_se_hizo IS NULL OR btrim(lo_que_se_hizo) <> '') AND (motivo IS NULL OR btrim(motivo) <> '') AND (observacion IS NULL OR btrim(observacion) <> '')");
                    table.ForeignKey(
                        name: "fk_etapa_servicio_servicio_servicio_id",
                        column: x => x.servicio_id,
                        principalTable: "servicio",
                        principalColumn: "evento_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_etapa_servicio_usuarios_autor_id",
                        column: x => x.autor_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "evidencia",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    servicio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    adjunto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_evidencia", x => x.id);
                    table.CheckConstraint("ck_evidencia_textos", "(descripcion IS NULL OR btrim(descripcion) <> '')");
                    table.CheckConstraint("ck_evidencia_tipo", "tipo IN ('resultado_herramienta', 'foto', 'captura')");
                    table.ForeignKey(
                        name: "fk_evidencia_adjunto_adjunto_id",
                        column: x => x.adjunto_id,
                        principalTable: "adjunto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_evidencia_servicio_servicio_id",
                        column: x => x.servicio_id,
                        principalTable: "servicio",
                        principalColumn: "evento_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_evidencia_usuarios_autor_id",
                        column: x => x.autor_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ficha_tecnica_foto_adjunto_id",
                table: "ficha_tecnica",
                column: "foto_adjunto_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_evento_tipo",
                table: "evento",
                sql: "tipo IN ('alta', 'confirmacion', 'rechazo', 'baja', 'servicio', 'cambio_componente', 'correccion')");

            migrationBuilder.CreateIndex(
                name: "ix_adjunto_autor_id",
                table: "adjunto",
                column: "autor_id");

            migrationBuilder.CreateIndex(
                name: "ix_adjunto_equipo_id",
                table: "adjunto",
                column: "equipo_id");

            migrationBuilder.CreateIndex(
                name: "ix_cambio_componente_equipo_destino_id",
                table: "cambio_componente",
                column: "equipo_destino_id");

            migrationBuilder.CreateIndex(
                name: "ix_cambio_componente_equipo_origen_id",
                table: "cambio_componente",
                column: "equipo_origen_id");

            migrationBuilder.CreateIndex(
                name: "ix_cambio_componente_servicio_id",
                table: "cambio_componente",
                column: "servicio_id");

            migrationBuilder.CreateIndex(
                name: "ix_correccion_evento_corregido_id",
                table: "correccion",
                column: "evento_corregido_id");

            migrationBuilder.CreateIndex(
                name: "ix_correccion_dato_personal_correccion_id",
                table: "correccion_dato_personal",
                column: "correccion_id");

            migrationBuilder.CreateIndex(
                name: "ix_etapa_servicio_autor_id",
                table: "etapa_servicio",
                column: "autor_id");

            migrationBuilder.CreateIndex(
                name: "ix_etapa_servicio_servicio_id_etapa",
                table: "etapa_servicio",
                columns: new[] { "servicio_id", "etapa" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_evento_interno_autor_id",
                table: "evento_interno",
                column: "autor_id");

            migrationBuilder.CreateIndex(
                name: "ix_evento_interno_evento_id_version",
                table: "evento_interno",
                columns: new[] { "evento_id", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_evidencia_adjunto_id",
                table: "evidencia",
                column: "adjunto_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_evidencia_autor_id",
                table: "evidencia",
                column: "autor_id");

            migrationBuilder.CreateIndex(
                name: "ix_evidencia_servicio_id",
                table: "evidencia",
                column: "servicio_id");

            migrationBuilder.CreateIndex(
                name: "ix_servicio_numero_orden",
                table: "servicio",
                column: "numero_orden",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_ficha_tecnica_adjunto_foto_adjunto_id",
                table: "ficha_tecnica",
                column: "foto_adjunto_id",
                principalTable: "adjunto",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // RNF-03: las tablas del historial tampoco se reescriben ni se borran, aunque alguien se salte la API.
            migrationBuilder.Sql("""
                CREATE TRIGGER tg_servicio_inmutable BEFORE UPDATE OR DELETE ON servicio
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_etapa_servicio_inmutable BEFORE UPDATE OR DELETE ON etapa_servicio
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_cambio_componente_inmutable BEFORE UPDATE OR DELETE ON cambio_componente
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_correccion_inmutable BEFORE UPDATE OR DELETE ON correccion
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_correccion_dato_personal_inmutable BEFORE UPDATE OR DELETE ON correccion_dato_personal
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_evento_interno_inmutable BEFORE UPDATE OR DELETE ON evento_interno
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_evidencia_inmutable BEFORE UPDATE OR DELETE ON evidencia
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_adjunto_inmutable BEFORE UPDATE OR DELETE ON adjunto
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                """);

            // Cada detalle apunta a un evento de su mismo tipo: un servicio no puede colgar de una baja.
            migrationBuilder.Sql("""
                CREATE FUNCTION vitae_exigir_tipo_evento() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM evento WHERE id = NEW.evento_id AND tipo = TG_ARGV[0]) THEN
                        RAISE EXCEPTION 'Cada fila de % debe apuntar a un evento de tipo %.', TG_TABLE_NAME, TG_ARGV[0]
                            USING ERRCODE = 'check_violation';
                    END IF;
                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER tg_servicio_tipo_evento BEFORE INSERT ON servicio
                    FOR EACH ROW EXECUTE FUNCTION vitae_exigir_tipo_evento('servicio');
                CREATE TRIGGER tg_cambio_componente_tipo_evento BEFORE INSERT ON cambio_componente
                    FOR EACH ROW EXECUTE FUNCTION vitae_exigir_tipo_evento('cambio_componente');
                CREATE TRIGGER tg_correccion_tipo_evento BEFORE INSERT ON correccion
                    FOR EACH ROW EXECUTE FUNCTION vitae_exigir_tipo_evento('correccion');
                """);

            // Etapas de un servicio: se revisan al confirmar la transacción (trigger diferido), porque un servicio
            // terminado se registra de una vez con todas sus etapas y EF no garantiza el orden de los INSERT.
            // Reglas: desde Ingreso, en orden y sin saltos; fechas que no retroceden; y como máximo un servicio
            // abierto (sin Entrega) por equipo.
            migrationBuilder.Sql("""
                CREATE FUNCTION vitae_validar_servicio() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE
                    id_servicio uuid := COALESCE((to_jsonb(NEW) ->> 'servicio_id')::uuid, (to_jsonb(NEW) ->> 'evento_id')::uuid);
                    id_equipo uuid;
                    cantidad int;
                    mayor int;
                    fechas_en_orden boolean;
                    abiertos int;
                BEGIN
                    SELECT count(*), coalesce(max(orden), 0), coalesce(bool_and(anterior IS NULL OR fecha >= anterior), true)
                      INTO cantidad, mayor, fechas_en_orden
                      FROM (SELECT o.orden, e.fecha, lag(e.fecha) OVER (ORDER BY o.orden) AS anterior
                              FROM etapa_servicio e
                              JOIN (VALUES ('ingreso', 1), ('diagnostico', 2), ('tratamiento', 3), ('entrega', 4)) AS o (etapa, orden)
                                ON o.etapa = e.etapa
                             WHERE e.servicio_id = id_servicio) AS etapas;

                    IF cantidad = 0 OR cantidad <> mayor THEN
                        RAISE EXCEPTION 'Las etapas del servicio % deben empezar en Ingreso y seguir en orden, sin saltos.', id_servicio
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'etapas_del_servicio';
                    END IF;
                    IF NOT fechas_en_orden THEN
                        RAISE EXCEPTION 'Las fechas de las etapas del servicio % no pueden retroceder.', id_servicio
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'etapas_del_servicio';
                    END IF;

                    SELECT equipo_id INTO id_equipo FROM evento WHERE id = id_servicio;
                    -- Bloquea el equipo hasta el fin de la transacción: si otra abre un servicio a la vez, espera aquí
                    -- y, al seguir, ve el servicio ya confirmado de la primera. NO KEY UPDATE y no UPDATE: las dos
                    -- transacciones ya tienen el KEY SHARE que toma la llave foránea del evento, y FOR UPDATE choca con
                    -- él (cada una esperaría a la otra).
                    PERFORM 1 FROM equipo WHERE id = id_equipo FOR NO KEY UPDATE;
                    SELECT count(*) INTO abiertos
                      FROM servicio s JOIN evento ev ON ev.id = s.evento_id
                     WHERE ev.equipo_id = id_equipo
                       AND NOT EXISTS (SELECT 1 FROM etapa_servicio e WHERE e.servicio_id = s.evento_id AND e.etapa = 'entrega');
                    IF abiertos > 1 THEN
                        RAISE EXCEPTION 'El equipo % ya tiene un servicio abierto: registra su entrega antes de abrir otro.', id_equipo
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'un_servicio_abierto';
                    END IF;
                    RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER tg_servicio_valido AFTER INSERT ON servicio
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION vitae_validar_servicio();
                CREATE CONSTRAINT TRIGGER tg_etapa_servicio_valida AFTER INSERT ON etapa_servicio
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION vitae_validar_servicio();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tg_etapa_servicio_valida ON etapa_servicio;
                DROP TRIGGER tg_servicio_valido ON servicio;
                DROP FUNCTION vitae_validar_servicio();
                DROP TRIGGER tg_correccion_tipo_evento ON correccion;
                DROP TRIGGER tg_cambio_componente_tipo_evento ON cambio_componente;
                DROP TRIGGER tg_servicio_tipo_evento ON servicio;
                DROP FUNCTION vitae_exigir_tipo_evento();
                DROP TRIGGER tg_servicio_inmutable ON servicio;
                DROP TRIGGER tg_etapa_servicio_inmutable ON etapa_servicio;
                DROP TRIGGER tg_cambio_componente_inmutable ON cambio_componente;
                DROP TRIGGER tg_correccion_inmutable ON correccion;
                DROP TRIGGER tg_correccion_dato_personal_inmutable ON correccion_dato_personal;
                DROP TRIGGER tg_evento_interno_inmutable ON evento_interno;
                DROP TRIGGER tg_evidencia_inmutable ON evidencia;
                DROP TRIGGER tg_adjunto_inmutable ON adjunto;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_ficha_tecnica_adjunto_foto_adjunto_id",
                table: "ficha_tecnica");

            migrationBuilder.DropTable(
                name: "cambio_componente");

            migrationBuilder.DropTable(
                name: "correccion_dato_personal");

            migrationBuilder.DropTable(
                name: "etapa_servicio");

            migrationBuilder.DropTable(
                name: "evento_interno");

            migrationBuilder.DropTable(
                name: "evidencia");

            migrationBuilder.DropTable(
                name: "correccion");

            migrationBuilder.DropTable(
                name: "adjunto");

            migrationBuilder.DropTable(
                name: "servicio");

            // Antes de esta migración no existían estos tipos: se pierden sus eventos (el trigger se apaga solo para esto).
            migrationBuilder.Sql("""
                ALTER TABLE evento DISABLE TRIGGER tg_evento_inmutable;
                DELETE FROM evento WHERE tipo IN ('servicio', 'cambio_componente', 'correccion');
                ALTER TABLE evento ENABLE TRIGGER tg_evento_inmutable;
                """);

            migrationBuilder.DropIndex(
                name: "ix_ficha_tecnica_foto_adjunto_id",
                table: "ficha_tecnica");

            migrationBuilder.DropCheckConstraint(
                name: "ck_evento_tipo",
                table: "evento");

            migrationBuilder.DropColumn(
                name: "foto_adjunto_id",
                table: "ficha_tecnica");

            migrationBuilder.DropSequence(
                name: "servicio_numero_orden_seq");

            migrationBuilder.AddCheckConstraint(
                name: "ck_evento_tipo",
                table: "evento",
                sql: "tipo IN ('alta', 'confirmacion', 'rechazo', 'baja')");
        }
    }
}
