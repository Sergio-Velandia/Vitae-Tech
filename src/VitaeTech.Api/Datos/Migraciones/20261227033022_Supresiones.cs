using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VitaeTech.Api.Datos.Migraciones
{
    /// <summary>
    /// Fase 5: borrado de datos personales (Ley 1581, RF-21). Lo registrado sigue sin poder cambiarse, con una sola excepción: tachar un
    /// fragmento, o reemplazar un archivo, dentro de una transacción que tenga una solicitud abierta (<c>vitae.supresion</c>). El trigger
    /// comprueba que lo único distinto sea ese fragmento y deja la constancia. Los textos que se pueden tachar pasan a <c>text</c>, porque la
    /// marca puede ser más larga que lo borrado; su largo lo valida la API.
    /// </summary>
    public partial class Supresiones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "motivo",
                table: "traslado_reservado",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500);

            migrationBuilder.AlterColumn<string>(
                name: "diagnostico",
                table: "traslado",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "lo_que_busca_cliente",
                table: "servicio",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "version_so",
                table: "ficha_tecnica",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "uso_principal",
                table: "ficha_tecnica",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "ubicacion",
                table: "ficha_tecnica",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "software_principal",
                table: "ficha_tecnica",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "sistema_operativo",
                table: "ficha_tecnica",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "red",
                table: "ficha_tecnica",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "procesador",
                table: "ficha_tecnica",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "placa_base",
                table: "ficha_tecnica",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "perifericos",
                table: "ficha_tecnica",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "horario_uso",
                table: "ficha_tecnica",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "grafica",
                table: "ficha_tecnica",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "fuente",
                table: "ficha_tecnica",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "asignado_a",
                table: "ficha_tecnica",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "antivirus",
                table: "ficha_tecnica",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "descripcion",
                table: "evidencia",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "notas",
                table: "evento_interno",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "motivo_cambio",
                table: "evento_interno",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "que_le_pasa",
                table: "evento",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "motivo",
                table: "evento",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "solucion_propuesta",
                table: "etapa_servicio",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "observacion",
                table: "etapa_servicio",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "motivo",
                table: "etapa_servicio",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "lo_que_se_hizo",
                table: "etapa_servicio",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "diagnostico",
                table: "etapa_servicio",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "serial",
                table: "equipo",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "modelo",
                table: "equipo",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "marca",
                table: "equipo",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "codigo_interno",
                table: "equipo",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "nombre",
                table: "empresa",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "contacto",
                table: "empresa",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "valor_nuevo",
                table: "correccion_dato_personal",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "valor_anterior",
                table: "correccion_dato_personal",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "motivo",
                table: "correccion",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500);

            migrationBuilder.AlterColumn<string>(
                name: "despues",
                table: "cambio_componente",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "componente",
                table: "cambio_componente",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "antes",
                table: "cambio_componente",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "supresion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    solicitada_en = table.Column<DateOnly>(type: "date", nullable: false),
                    limite = table.Column<DateOnly>(type: "date", nullable: false),
                    motivo = table.Column<string>(type: "text", nullable: false),
                    registrada_por = table.Column<Guid>(type: "uuid", nullable: false),
                    registrada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atendida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    atendida_por = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_supresion", x => x.id);
                    table.CheckConstraint("ck_supresion_atendida", "(atendida_en IS NULL) = (atendida_por IS NULL)");
                    table.CheckConstraint("ck_supresion_limite", "limite > solicitada_en");
                    table.CheckConstraint("ck_supresion_motivo", "btrim(motivo) <> ''");
                    table.ForeignKey(
                        name: "fk_supresion_usuarios_atendida_por",
                        column: x => x.atendida_por,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_supresion_usuarios_registrada_por",
                        column: x => x.registrada_por,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_supresion_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "supresion_registro",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    supresion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tabla = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                    registro_id = table.Column<Guid>(type: "uuid", nullable: false),
                    campo = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_supresion_registro", x => x.id);
                    table.ForeignKey(
                        name: "fk_supresion_registro_supresiones_supresion_id",
                        column: x => x.supresion_id,
                        principalTable: "supresion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_supresion_registro_usuarios_autor_id",
                        column: x => x.autor_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_usuario_datos_borrados",
                table: "usuario",
                sql: "datos_borrados_en IS NULL OR (NOT activo AND hash_contrasena = '' AND nombre = 'Persona eliminada' AND correo = 'borrado-' || id || '@vitaetech.invalid')");

            migrationBuilder.CreateIndex(
                name: "ix_supresion_atendida_por",
                table: "supresion",
                column: "atendida_por");

            migrationBuilder.CreateIndex(
                name: "ix_supresion_registrada_por",
                table: "supresion",
                column: "registrada_por");

            migrationBuilder.CreateIndex(
                name: "ix_supresion_usuario_id",
                table: "supresion",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_supresion_registro_autor_id",
                table: "supresion_registro",
                column: "autor_id");

            migrationBuilder.CreateIndex(
                name: "ix_supresion_registro_supresion_id",
                table: "supresion_registro",
                column: "supresion_id");

            migrationBuilder.Sql("""
                -- Lo que se lee donde había un dato borrado.
                CREATE FUNCTION vitae_marca_borrado() RETURNS text LANGUAGE sql IMMUTABLE AS $$ SELECT '[dato personal borrado]' $$;

                -- La expresión que encuentra un fragmento: sin distinguir mayúsculas, tildes ni espacios de más, y solo palabras completas
                -- ("Ana" no toca "ventana"). NULL si no hay nada que buscar.
                CREATE FUNCTION vitae_patron(fragmento text) RETURNS text LANGUAGE plpgsql IMMUTABLE AS $$
                DECLARE
                    limpio text := regexp_replace(btrim(normalize(fragmento, NFC), E' \t\r\n'), '\s+', ' ', 'g');
                    grupos CONSTANT text[] := ARRAY['aáàäâãåAÁÀÄÂÃÅ', 'eéèëêEÉÈËÊ', 'iíìïîIÍÌÏÎ', 'oóòöôõOÓÒÖÔÕ', 'uúùüûUÚÙÜÛ', 'nñNÑ', 'cçCÇ'];
                    letra text;
                    grupo text;
                    patron text := '';
                BEGIN
                    IF limpio IS NULL OR length(limpio) < 3 OR limpio !~ '[[:alnum:]]' THEN
                        RETURN NULL;
                    END IF;
                    FOREACH letra IN ARRAY regexp_split_to_array(limpio, '') LOOP
                        SELECT g INTO grupo FROM unnest(grupos) g WHERE strpos(g, letra) > 0;
                        patron := patron || CASE
                            WHEN grupo IS NOT NULL THEN '[' || grupo || ']'
                            WHEN letra = ' ' THEN '\s+'
                            WHEN letra ~ '[[:alnum:]]' THEN letra
                            ELSE '\' || letra
                        END;
                    END LOOP;
                    RETURN CASE WHEN left(limpio, 1) ~ '[[:alnum:]]' THEN '(?<![[:alnum:]])' ELSE '' END || patron
                        || CASE WHEN right(limpio, 1) ~ '[[:alnum:]]' THEN '(?![[:alnum:]])' ELSE '' END;
                END;
                $$;

                -- El texto con ese fragmento tachado. No busca dentro de una marca anterior, y si no hay nada que tachar lo devuelve igual.
                CREATE FUNCTION vitae_tachar_texto(texto text, patron text) RETURNS text LANGUAGE sql IMMUTABLE AS $$
                    SELECT CASE
                        WHEN patron IS NULL OR texto IS NULL OR normalize(texto, NFC) !~* patron THEN texto
                        ELSE (SELECT string_agg(regexp_replace(parte, patron, vitae_marca_borrado(), 'gi'), vitae_marca_borrado() ORDER BY n)
                                FROM unnest(string_to_array(normalize(texto, NFC), vitae_marca_borrado())) WITH ORDINALITY AS p(parte, n))
                    END
                $$;

                -- Lo mismo en cada texto de un JSON. No toca claves, números ni los valores que tienen que seguir siendo una fecha, un id o una
                -- opción de una lista: con ellos tachados, la API no podría leer esa versión.
                CREATE FUNCTION vitae_tachar_json(dato jsonb, patron text) RETURNS jsonb LANGUAGE plpgsql IMMUTABLE AS $$
                BEGIN
                    RETURN CASE jsonb_typeof(dato)
                        WHEN 'string' THEN to_jsonb(vitae_tachar_texto(dato #>> '{}', patron))
                        WHEN 'object' THEN (
                            SELECT COALESCE(jsonb_object_agg(clave, CASE
                                WHEN clave IN ('etapa', 'tipo', 'clase', 'campoFicha', 'almacenamientoTipo', 'estadoFisico', 'fecha', 'fechaCompra',
                                               'garantiaHasta', 'fotoAdjuntoId') THEN valor
                                ELSE vitae_tachar_json(valor, patron) END), '{}'::jsonb)
                              FROM jsonb_each(dato) AS c(clave, valor))
                        WHEN 'array' THEN (
                            SELECT COALESCE(jsonb_agg(vitae_tachar_json(valor, patron) ORDER BY n), '[]'::jsonb)
                              FROM jsonb_array_elements(dato) WITH ORDINALITY AS e(valor, n))
                        ELSE dato
                    END;
                END;
                $$;

                -- Si esta transacción dice que está borrando datos. Que la solicitud exista y siga abierta lo comprueba cada trigger.
                CREATE FUNCTION vitae_en_supresion() RETURNS boolean LANGUAGE sql STABLE AS $$
                    SELECT COALESCE(current_setting('vitae.supresion', true), '') <> ''
                $$;

                CREATE FUNCTION vitae_supresion_abierta() RETURNS uuid LANGUAGE sql STABLE AS $$
                    SELECT s.id FROM supresion s
                     WHERE s.id = NULLIF(current_setting('vitae.supresion', true), '')::uuid AND s.atendida_en IS NULL
                $$;

                CREATE FUNCTION vitae_anotar_supresion(solicitud uuid, tabla text, registro uuid, campo text) RETURNS void LANGUAGE sql AS $$
                    INSERT INTO supresion_registro (supresion_id, autor_id, tabla, registro_id, campo)
                    VALUES (solicitud, NULLIF(current_setting('vitae.autor', true), '')::uuid, tabla, registro, campo)
                $$;

                -- Los argumentos son las columnas de texto libre. Lo demás (fechas, autores, etapas) no cambia nunca, y nada se borra.
                CREATE FUNCTION vitae_solo_tachar() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE
                    solicitud uuid;
                    patron text;
                    viejo jsonb;
                    nuevo jsonb;
                    columna text;
                    permitido boolean := false;
                BEGIN
                    IF TG_OP = 'UPDATE' AND vitae_en_supresion() THEN
                        solicitud := vitae_supresion_abierta();
                        patron := vitae_patron(current_setting('vitae.fragmento', true));
                        viejo := to_jsonb(OLD);
                        nuevo := to_jsonb(NEW);
                        permitido := solicitud IS NOT NULL AND (viejo - TG_ARGV) = (nuevo - TG_ARGV);
                    END IF;
                    IF permitido THEN
                        FOREACH columna IN ARRAY TG_ARGV LOOP
                            CONTINUE WHEN nuevo -> columna = viejo -> columna;
                            permitido := permitido AND patron IS NOT NULL AND nuevo -> columna = vitae_tachar_json(viejo -> columna, patron);
                            EXIT WHEN NOT permitido;
                            PERFORM vitae_anotar_supresion(solicitud, TG_TABLE_NAME::text,
                                COALESCE(nuevo ->> 'id', nuevo ->> 'evento_id', nuevo ->> 'equipo_id')::uuid, columna);
                        END LOOP;
                    END IF;
                    -- El mensaje nunca dice el contenido: termina en los registros del servidor.
                    IF NOT permitido THEN
                        RAISE EXCEPTION 'Vitae Tech no permite % en la tabla %: el historial de los equipos se conserva completo.', TG_OP, TG_TABLE_NAME
                            USING ERRCODE = 'restrict_violation';
                    END IF;
                    RETURN NEW;
                END;
                $$;

                -- Un archivo solo se puede reemplazar completo, y solo por la imagen que dice que se borró (Privacidad/archivo-borrado.png).
                CREATE FUNCTION vitae_huella_archivo_borrado() RETURNS bytea LANGUAGE sql IMMUTABLE AS $$
                    SELECT '\xfdc7a6741f8a9b381c13a80100aefb17c79082889b4e53691017dec767ccb3df'::bytea
                $$;

                CREATE FUNCTION vitae_solo_borrar_archivo() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE
                    solicitud uuid := CASE WHEN TG_OP = 'UPDATE' THEN vitae_supresion_abierta() END;
                BEGIN
                    IF solicitud IS NULL
                        OR (NEW.id, NEW.equipo_id, NEW.empresa_id, NEW.creado_en, NEW.autor_id)
                            IS DISTINCT FROM (OLD.id, OLD.equipo_id, OLD.empresa_id, OLD.creado_en, OLD.autor_id)
                        OR sha256(NEW.contenido) <> vitae_huella_archivo_borrado()
                        OR NEW.sha256 <> vitae_huella_archivo_borrado()
                        OR NEW.tipo_contenido <> 'image/png'
                        OR NEW.tamano_original <> octet_length(NEW.contenido)
                    THEN
                        RAISE EXCEPTION 'Vitae Tech no permite % en la tabla %: el historial de los equipos se conserva completo.', TG_OP, TG_TABLE_NAME
                            USING ERRCODE = 'restrict_violation';
                    END IF;
                    PERFORM vitae_anotar_supresion(solicitud, TG_TABLE_NAME::text, NEW.id, 'contenido');
                    RETURN NEW;
                END;
                $$;

                -- Borrar los datos de una cuenta también pide una solicitud abierta, y no tiene vuelta. La del técnico no se borra así.
                CREATE FUNCTION vitae_borrar_cuenta() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE
                    solicitud uuid := vitae_supresion_abierta();
                BEGIN
                    IF OLD.datos_borrados_en IS NOT NULL OR solicitud IS NULL OR NEW.rol <> 'cliente' OR OLD.rol <> 'cliente' OR NEW.id <> OLD.id THEN
                        RAISE EXCEPTION 'Vitae Tech no permite este cambio en la tabla %: los datos de una cuenta se borran una vez y con una solicitud.', TG_TABLE_NAME
                            USING ERRCODE = 'restrict_violation';
                    END IF;
                    PERFORM vitae_anotar_supresion(solicitud, TG_TABLE_NAME::text, NEW.id, 'cuenta');
                    RETURN NEW;
                END;
                $$;

                -- La solicitud: mientras está abierta cambian el motivo, la cuenta (una vez) y su cierre. Después, nada.
                CREATE FUNCTION vitae_cambiar_supresion() RETURNS trigger LANGUAGE plpgsql AS $$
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
                """);

            migrationBuilder.Sql("""
                DROP TRIGGER tg_evento_inmutable ON evento;
                CREATE TRIGGER tg_evento_inmutable BEFORE UPDATE OR DELETE ON evento
                    FOR EACH ROW EXECUTE FUNCTION vitae_solo_tachar(motivo, version_anterior, que_le_pasa);
                DROP TRIGGER tg_servicio_inmutable ON servicio;
                CREATE TRIGGER tg_servicio_inmutable BEFORE UPDATE OR DELETE ON servicio
                    FOR EACH ROW EXECUTE FUNCTION vitae_solo_tachar(lo_que_busca_cliente);
                DROP TRIGGER tg_etapa_servicio_inmutable ON etapa_servicio;
                CREATE TRIGGER tg_etapa_servicio_inmutable BEFORE UPDATE OR DELETE ON etapa_servicio
                    FOR EACH ROW EXECUTE FUNCTION vitae_solo_tachar(diagnostico, solucion_propuesta, lo_que_se_hizo, motivo, observacion);
                DROP TRIGGER tg_cambio_componente_inmutable ON cambio_componente;
                CREATE TRIGGER tg_cambio_componente_inmutable BEFORE UPDATE OR DELETE ON cambio_componente
                    FOR EACH ROW EXECUTE FUNCTION vitae_solo_tachar(componente, antes, despues);
                DROP TRIGGER tg_correccion_inmutable ON correccion;
                CREATE TRIGGER tg_correccion_inmutable BEFORE UPDATE OR DELETE ON correccion
                    FOR EACH ROW EXECUTE FUNCTION vitae_solo_tachar(motivo, version_anterior, version_nueva);
                DROP TRIGGER tg_correccion_dato_personal_inmutable ON correccion_dato_personal;
                CREATE TRIGGER tg_correccion_dato_personal_inmutable BEFORE UPDATE OR DELETE ON correccion_dato_personal
                    FOR EACH ROW EXECUTE FUNCTION vitae_solo_tachar(valor_anterior, valor_nuevo);
                DROP TRIGGER tg_evento_interno_inmutable ON evento_interno;
                CREATE TRIGGER tg_evento_interno_inmutable BEFORE UPDATE OR DELETE ON evento_interno
                    FOR EACH ROW EXECUTE FUNCTION vitae_solo_tachar(notas, motivo_cambio);
                DROP TRIGGER tg_evidencia_inmutable ON evidencia;
                CREATE TRIGGER tg_evidencia_inmutable BEFORE UPDATE OR DELETE ON evidencia
                    FOR EACH ROW EXECUTE FUNCTION vitae_solo_tachar(descripcion);
                DROP TRIGGER tg_traslado_inmutable ON traslado;
                CREATE TRIGGER tg_traslado_inmutable BEFORE UPDATE OR DELETE ON traslado
                    FOR EACH ROW EXECUTE FUNCTION vitae_solo_tachar(diagnostico);
                DROP TRIGGER tg_traslado_reservado_inmutable ON traslado_reservado;
                CREATE TRIGGER tg_traslado_reservado_inmutable BEFORE UPDATE OR DELETE ON traslado_reservado
                    FOR EACH ROW EXECUTE FUNCTION vitae_solo_tachar(motivo, datos_anteriores);

                CREATE TRIGGER tg_ficha_tecnica_tachado BEFORE UPDATE ON ficha_tecnica
                    FOR EACH ROW WHEN (vitae_en_supresion()) EXECUTE FUNCTION vitae_solo_tachar(procesador, sistema_operativo, version_so, uso_principal, asignado_a, placa_base, grafica, fuente, red, perifericos, software_principal, antivirus, ubicacion, horario_uso);
                CREATE TRIGGER tg_equipo_tachado BEFORE UPDATE ON equipo
                    FOR EACH ROW WHEN (vitae_en_supresion()) EXECUTE FUNCTION vitae_solo_tachar(marca, modelo, serial, codigo_interno);
                CREATE TRIGGER tg_empresa_tachado BEFORE UPDATE ON empresa
                    FOR EACH ROW WHEN (vitae_en_supresion()) EXECUTE FUNCTION vitae_solo_tachar(nombre, contacto);
                CREATE TRIGGER tg_supresion_tachado BEFORE UPDATE ON supresion
                    FOR EACH ROW WHEN (vitae_en_supresion()) EXECUTE FUNCTION vitae_solo_tachar(motivo);

                DROP TRIGGER tg_adjunto_inmutable ON adjunto;
                CREATE TRIGGER tg_adjunto_inmutable BEFORE UPDATE OR DELETE ON adjunto
                    FOR EACH ROW EXECUTE FUNCTION vitae_solo_borrar_archivo();
                CREATE TRIGGER tg_usuario_datos_borrados BEFORE UPDATE ON usuario
                    FOR EACH ROW WHEN (OLD.datos_borrados_en IS NOT NULL OR NEW.datos_borrados_en IS NOT NULL) EXECUTE FUNCTION vitae_borrar_cuenta();
                CREATE TRIGGER tg_supresion_cambio BEFORE UPDATE ON supresion
                    FOR EACH ROW WHEN (NOT vitae_en_supresion()) EXECUTE FUNCTION vitae_cambiar_supresion();
                CREATE TRIGGER tg_supresion_sin_borrado BEFORE DELETE ON supresion
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                CREATE TRIGGER tg_supresion_registro_inmutable BEFORE UPDATE OR DELETE ON supresion_registro
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tg_evento_inmutable ON evento;
                CREATE TRIGGER tg_evento_inmutable BEFORE UPDATE OR DELETE ON evento
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                DROP TRIGGER tg_servicio_inmutable ON servicio;
                CREATE TRIGGER tg_servicio_inmutable BEFORE UPDATE OR DELETE ON servicio
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                DROP TRIGGER tg_etapa_servicio_inmutable ON etapa_servicio;
                CREATE TRIGGER tg_etapa_servicio_inmutable BEFORE UPDATE OR DELETE ON etapa_servicio
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                DROP TRIGGER tg_cambio_componente_inmutable ON cambio_componente;
                CREATE TRIGGER tg_cambio_componente_inmutable BEFORE UPDATE OR DELETE ON cambio_componente
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                DROP TRIGGER tg_correccion_inmutable ON correccion;
                CREATE TRIGGER tg_correccion_inmutable BEFORE UPDATE OR DELETE ON correccion
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                DROP TRIGGER tg_correccion_dato_personal_inmutable ON correccion_dato_personal;
                CREATE TRIGGER tg_correccion_dato_personal_inmutable BEFORE UPDATE OR DELETE ON correccion_dato_personal
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                DROP TRIGGER tg_evento_interno_inmutable ON evento_interno;
                CREATE TRIGGER tg_evento_interno_inmutable BEFORE UPDATE OR DELETE ON evento_interno
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                DROP TRIGGER tg_evidencia_inmutable ON evidencia;
                CREATE TRIGGER tg_evidencia_inmutable BEFORE UPDATE OR DELETE ON evidencia
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                DROP TRIGGER tg_traslado_inmutable ON traslado;
                CREATE TRIGGER tg_traslado_inmutable BEFORE UPDATE OR DELETE ON traslado
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                DROP TRIGGER tg_traslado_reservado_inmutable ON traslado_reservado;
                CREATE TRIGGER tg_traslado_reservado_inmutable BEFORE UPDATE OR DELETE ON traslado_reservado
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                DROP TRIGGER tg_adjunto_inmutable ON adjunto;
                CREATE TRIGGER tg_adjunto_inmutable BEFORE UPDATE OR DELETE ON adjunto
                    FOR EACH ROW EXECUTE FUNCTION vitae_rechazar_cambio();
                DROP TRIGGER tg_ficha_tecnica_tachado ON ficha_tecnica;
                DROP TRIGGER tg_equipo_tachado ON equipo;
                DROP TRIGGER tg_empresa_tachado ON empresa;
                DROP TRIGGER tg_supresion_tachado ON supresion;
                DROP TRIGGER tg_usuario_datos_borrados ON usuario;
                DROP TRIGGER tg_supresion_cambio ON supresion;
                DROP FUNCTION vitae_solo_tachar();
                DROP FUNCTION vitae_solo_borrar_archivo();
                DROP FUNCTION vitae_borrar_cuenta();
                DROP FUNCTION vitae_cambiar_supresion();
                DROP FUNCTION vitae_anotar_supresion(uuid, text, uuid, text);
                DROP FUNCTION vitae_supresion_abierta();
                DROP FUNCTION vitae_en_supresion();
                DROP FUNCTION vitae_huella_archivo_borrado();
                DROP FUNCTION vitae_tachar_json(jsonb, text);
                DROP FUNCTION vitae_tachar_texto(text, text);
                DROP FUNCTION vitae_patron(text);
                DROP FUNCTION vitae_marca_borrado();
                """);

            migrationBuilder.DropTable(
                name: "supresion_registro");

            migrationBuilder.DropTable(
                name: "supresion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_usuario_datos_borrados",
                table: "usuario");

            migrationBuilder.AlterColumn<string>(
                name: "motivo",
                table: "traslado_reservado",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "diagnostico",
                table: "traslado",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "lo_que_busca_cliente",
                table: "servicio",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "version_so",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "uso_principal",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "ubicacion",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "software_principal",
                table: "ficha_tecnica",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "sistema_operativo",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "red",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "procesador",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "placa_base",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "perifericos",
                table: "ficha_tecnica",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "horario_uso",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "grafica",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "fuente",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "asignado_a",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "antivirus",
                table: "ficha_tecnica",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "descripcion",
                table: "evidencia",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "notas",
                table: "evento_interno",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "motivo_cambio",
                table: "evento_interno",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "que_le_pasa",
                table: "evento",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "motivo",
                table: "evento",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "solucion_propuesta",
                table: "etapa_servicio",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "observacion",
                table: "etapa_servicio",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "motivo",
                table: "etapa_servicio",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "lo_que_se_hizo",
                table: "etapa_servicio",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "diagnostico",
                table: "etapa_servicio",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "serial",
                table: "equipo",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "modelo",
                table: "equipo",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "marca",
                table: "equipo",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "codigo_interno",
                table: "equipo",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "nombre",
                table: "empresa",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "contacto",
                table: "empresa",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "valor_nuevo",
                table: "correccion_dato_personal",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "valor_anterior",
                table: "correccion_dato_personal",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "motivo",
                table: "correccion",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "despues",
                table: "cambio_componente",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "componente",
                table: "cambio_componente",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "antes",
                table: "cambio_componente",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);
        }
    }
}
