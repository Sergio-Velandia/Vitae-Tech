using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Privacidad;
using VitaeTech.Api.Tests.Infra;
using VitaeTech.Api.Usuarios;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Borrado de datos personales (RF-21). Cada escenario usa una persona ficticia con un nombre único, la "marca", escrito en todos los
/// lugares donde podría haber un dato: si queda en alguno, la prueba lo dice.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public class SupresionesTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Columnas de texto donde no puede haber datos de una persona atendida, y por qué.</summary>
    private static readonly HashSet<string> _sinDatosPersonales =
    [
        // Listas cerradas, con un CHECK o una llave.
        "adjunto.tipo_contenido", "adjunto.codificacion", "autorizacion.medio", "cambio_componente.clase", "cambio_componente.campo_ficha",
        "correccion.objetivo", "correccion_dato_personal.campo", "empresa.tipo", "equipo.tipo", "equipo.estado", "etapa_servicio.etapa",
        "evento.tipo", "evento.rol_autor", "evidencia.tipo", "ficha_tecnica.almacenamiento_tipo", "ficha_tecnica.estado_fisico", "usuario.rol",
        "refresh_token.motivo_revocacion", "supresion.medio", "supresion_registro.tabla", "supresion_registro.campo",
        // Los genera la API.
        "equipo.codigo_qr", "refresh_token.hash_token", "invitacion.hash_token",
        // Del responsable, no de las personas atendidas.
        "aviso_publicado.aviso", "aviso_publicado.politica", "aviso_publicado.responsable", "aviso_publicado.huella",
        // Se borran con la cuenta, no con el tachado.
        "usuario.nombre", "usuario.correo", "usuario.hash_contrasena",
        "__EFMigrationsHistory.migration_id", "__EFMigrationsHistory.product_version",
    ];

    private sealed record Escenario(string Marca, Usuario Persona, Equipo Equipo, Guid ServicioId, Guid EtapaId, Guid AdjuntoId, HttpClient Admin);

    private async Task<NpgsqlConnection> ConexionAsync()
    {
        var conexion = new NpgsqlConnection(api.CadenaConexion);
        await conexion.OpenAsync(Ct);
        return conexion;
    }

    private async Task<List<T>> ColumnaAsync<T>(string sql)
    {
        await using var conexion = await ConexionAsync();
        await using var comando = new NpgsqlCommand(sql, conexion);
        await using var lector = await comando.ExecuteReaderAsync(Ct);
        var valores = new List<T>();
        while (await lector.ReadAsync(Ct))
        {
            valores.Add(lector.GetFieldValue<T>(0));
        }

        return valores;
    }

    /// <summary>En qué columnas de toda la base aparece un texto, también dentro de los archivos.</summary>
    private async Task<List<string>> DondeEstaAsync(string marca)
    {
        var columnas = await ColumnaAsync<string>("""
            SELECT format('SELECT %L WHERE EXISTS (SELECT 1 FROM %I WHERE %s)', c.table_name || '.' || c.column_name, c.table_name,
                CASE WHEN c.data_type = 'bytea' THEN format('position(convert_to(''MARCA'', ''UTF8'') IN %I) > 0', c.column_name)
                     ELSE format('%I::text ILIKE ''%%MARCA%%''', c.column_name) END)
              FROM information_schema.columns c JOIN information_schema.tables t USING (table_schema, table_name)
             WHERE c.table_schema = 'public' AND t.table_type = 'BASE TABLE' AND c.data_type IN ('text', 'character varying', 'jsonb', 'bytea')
            """);
        return await ColumnaAsync<string>(string.Join("\nUNION ALL\n", columnas).Replace("MARCA", marca, StringComparison.Ordinal));
    }

    /// <summary>Una persona con cuenta y su nombre escrito en cada columna de <see cref="CamposConTexto"/>, y en un archivo.</summary>
    private async Task<Escenario> PrepararAsync()
    {
        var marca = $"Zoila{Guid.NewGuid().ToString("N")[..8]}";
        var persona = await api.Datos.CrearUsuarioAsync();
        var empresa = await api.Datos.CrearEmpresaAsync();
        var otra = await api.Datos.CrearEmpresaAsync();
        await api.Datos.AsignarAsync(persona, empresa);
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var ahora = DateTimeOffset.UtcNow.AddHours(-3);
        var texto = $"Lo trajo {marca} por la mañana.";
        var version = $$$"""{"identificacion":{"marca":"Una","codigoInterno":"PC-{{{marca}}}"},"ficha":{"ubicacion":"Oficina de {{{marca}}}","almacenamientoTipo":"ssd","ramGb":8}}""";
        var historial = await api.Datos.CrearHistorialCompletoAsync(equipo);
        var admin = api.Datos.Admin.Id;
        T Evento<T>(Func<T> crear) where T : Evento
        {
            var evento = crear();
            (evento.EquipoId, evento.Fecha, evento.AutorId, evento.RolAutor) = (equipo.Id, ahora, admin, Rol.Admin);
            return evento;
        }

        var servicio = Evento(() => new EventoServicio { EmpresaId = empresa.Id });
        servicio.Servicio = new Servicio { LoQueBuscaCliente = texto };
        var etapas = new[] { Etapa.Ingreso, Etapa.Diagnostico, Etapa.Tratamiento, Etapa.Entrega }.Select((etapa, i) => new EtapaServicio
        {
            Etapa = etapa,
            Fecha = ahora.AddMinutes(i),
            AutorId = admin,
            Observacion = texto,
            Diagnostico = etapa == Etapa.Diagnostico ? texto : null,
            SolucionPropuesta = etapa == Etapa.Diagnostico ? texto : null,
            LoQueSeHizo = etapa == Etapa.Tratamiento ? texto : null,
            Motivo = etapa == Etapa.Tratamiento ? texto : null,
        }).ToList();
        etapas.ForEach(servicio.Servicio.Etapas.Add);
        var cambio = Evento(() => new EventoCambioComponente { EmpresaId = empresa.Id });
        cambio.Cambio = new CambioComponente { Servicio = servicio.Servicio, Clase = ClaseCambio.Hardware, Componente = texto, Antes = texto, Despues = texto };
        var correccion = Evento(() => new EventoCorreccion { EmpresaId = empresa.Id });
        correccion.Correccion = new Correccion
        {
            Objetivo = ObjetivoCorreccion.Equipo,
            Motivo = texto,
            VersionAnterior = version,
            VersionNueva = version,
            DatosPersonales = { new CorreccionDatoPersonal { Campo = CorreccionDatoPersonal.CampoAsignadoA, ValorAnterior = marca, ValorNuevo = $"{marca} y Caja" } },
        };
        var alta = Evento(() => new EventoAlta { EmpresaId = empresa.Id, QueLePasa = texto });
        var confirmacion = Evento(() => new EventoConfirmacion { EmpresaId = empresa.Id, VersionAnterior = version });
        var baja = Evento(() => new EventoBaja { EmpresaId = empresa.Id, Motivo = texto });
        // La persona también registró algo: su evento tiene que seguir siendo suyo.
        (alta.AutorId, alta.RolAutor) = (persona.Id, Rol.Cliente);
        var traslado = Evento(() => new EventoTraslado { EmpresaId = empresa.Id });
        traslado.Traslado = new Traslado { Diagnostico = texto };
        var contenido = Encoding.UTF8.GetBytes($"Usuario de Windows: {marca}");
        var evidencia = new Evidencia
        {
            Servicio = servicio.Servicio,
            Tipo = TipoEvidencia.ResultadoHerramienta,
            Descripcion = texto,
            Fecha = ahora,
            AutorId = admin,
            Adjunto = new Adjunto
            {
                EquipoId = equipo.Id,
                EmpresaId = empresa.Id,
                TipoContenido = Adjunto.Texto,
                TamanoOriginal = contenido.Length,
                TamanoGuardado = contenido.Length,
                Sha256 = SHA256.HashData(contenido),
                Contenido = contenido,
                CreadoEn = ahora,
                AutorId = admin,
            },
        };
        await using (var db = api.Datos.NuevoContexto())
        {
            db.Eventos.AddRange(servicio, cambio, correccion, alta, confirmacion, baja, traslado);
            db.Evidencias.Add(evidencia);
            db.EventosInternos.Add(new EventoInterno { EventoId = historial.Cambio.Id, Notas = texto, MotivoCambio = texto, Fecha = ahora, AutorId = admin });
            await db.SaveChangesAsync(Ct);
            db.TrasladosReservados.Add(new TrasladoReservado
            {
                EventoId = traslado.Id,
                EmpresaOrigenId = otra.Id,
                EmpresaDestinoId = empresa.Id,
                Motivo = texto,
                DatosAnteriores = version,
            });
            await db.SaveChangesAsync(Ct);
            await db.Usuarios.Where(u => u.Id == persona.Id).ExecuteUpdateAsync(s => s
                .SetProperty(u => u.Nombre, $"{marca} de la Quintana").SetProperty(u => u.Correo, $"{marca.ToLowerInvariant()}@ejemplo.test"), Ct);
            await db.Empresas.Where(e => e.Id == empresa.Id).ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Nombre, $"{marca}, persona natural").SetProperty(e => e.Contacto, $"{marca.ToLowerInvariant()}@ejemplo.test"), Ct);
        }

        // Los campos que sí se pueden editar: todos los del catálogo.
        await using var conexion = await ConexionAsync();
        foreach (var tabla in new[] { ("ficha_tecnica", "equipo_id"), ("equipo", "id") })
        {
            var columnas = CamposConTexto.Todos.Where(c => c.Tabla == tabla.Item1).Select(c => $"{c.Columna} = '{marca} {c.Columna}'");
            await using var comando = new NpgsqlCommand($"UPDATE {tabla.Item1} SET {string.Join(", ", columnas)} WHERE {tabla.Item2} = '{equipo.Id}'", conexion);
            Assert.Equal(1, await comando.ExecuteNonQueryAsync(Ct));
        }

        return new Escenario(marca, persona, equipo, servicio.Id, etapas[1].Id, evidencia.Adjunto.Id, await api.ClienteComoAsync(api.Datos.Admin));
    }

    private static async Task<Guid> SolicitarAsync(HttpClient admin, Guid? usuarioId = null)
    {
        var respuesta = await admin.PostAsJsonAsync("/api/supresiones", new { solicitadaEn = "2026-01-05", medio = "correo", usuarioId }, Http.Json, Ct);
        return (await respuesta.LeerAsync<SupresionDetalleDto>()).Solicitud.Id;
    }

    private static async Task<ResultadoBusqueda> BuscarAsync(HttpClient admin, Guid solicitud, string fragmento) =>
        await (await admin.PostAsJsonAsync($"/api/supresiones/{solicitud}/buscar", new { fragmento }, Http.Json, Ct)).LeerAsync<ResultadoBusqueda>();

    private static Task<HttpResponseMessage> TacharAsync(HttpClient admin, Guid solicitud, string fragmento, IEnumerable<CoincidenciaDto> donde, bool confirmo = true) =>
        admin.PostAsJsonAsync($"/api/supresiones/{solicitud}/tachar",
            new { fragmento, confirmo, registros = donde.Select(c => new { c.Tabla, c.RegistroId, c.Campo }) }, Http.Json, Ct);

    /// <summary>Todo el historial del equipo sin los textos que se pueden tachar: fechas, autores, etapas, tipos y cuántos hay.</summary>
    private Task<List<string>> EsqueletoAsync(Guid equipoId)
    {
        var tablas = CamposConTexto.Todos.Where(c => c.Tabla is not ("empresa" or "equipo" or "ficha_tecnica")).GroupBy(c => c.Tabla);
        return ColumnaAsync<string>(string.Join("\nUNION ALL\n", tablas.Select(t => $"""
            SELECT '{t.Key}' || (to_jsonb(t) - ARRAY[{string.Join(", ", t.Select(c => $"'{c.Columna}'"))}])::text FROM {t.Key} t
              JOIN evento e ON e.id = {t.First().Evento} WHERE e.equipo_id = '{equipoId}'
            """)) + "\nORDER BY 1");
    }

    [Fact]
    public async Task No_queda_rastro_del_dato_en_ninguna_columna_y_el_historial_sigue_completo()
    {
        var e = await PrepararAsync();
        // El escenario sí ensucia todo lo que se puede tachar: si se agrega una columna al catálogo, hay que ponerle la marca aquí.
        var antes = await DondeEstaAsync(e.Marca);
        var catalogo = CamposConTexto.Todos.Select(c => $"{c.Tabla}.{c.Columna}").ToList();
        Assert.Empty(catalogo.Except(antes));
        Assert.Contains("adjunto.contenido", antes);
        var esqueleto = await EsqueletoAsync(e.Equipo.Id);

        var solicitud = await SolicitarAsync(e.Admin, e.Persona.Id);
        var hallado = await BuscarAsync(e.Admin, solicitud, e.Marca);
        Assert.Equal(catalogo.Order(), hallado.Coincidencias.Select(c => $"{c.Tabla}.{c.Campo}").Distinct().Order());
        Assert.False(hallado.HayMas);
        Assert.Equal(e.Persona.Id, Assert.Single(hallado.Cuentas).Id);
        Assert.All(hallado.Coincidencias, c => Assert.Contains(Supresion.Marca, c.Despues));
        Assert.All(hallado.Coincidencias, c => Assert.DoesNotContain(e.Marca, c.Despues, StringComparison.OrdinalIgnoreCase));

        // Sin mayúsculas también lo encuentra.
        Assert.Equal(HttpStatusCode.NoContent, (await TacharAsync(e.Admin, solicitud, e.Marca.ToLowerInvariant(), hallado.Coincidencias)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await e.Admin.PostAsJsonAsync($"/api/supresiones/{solicitud}/archivos/{e.AdjuntoId}/borrar", new { confirmo = true }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await e.Admin.PostAsJsonAsync($"/api/supresiones/{solicitud}/cuenta", new { usuarioId = e.Persona.Id, confirmo = true }, Ct)).StatusCode);

        // Ni en el historial, ni en las copias, ni en la constancia, ni en ninguna otra parte.
        Assert.Empty(await DondeEstaAsync(e.Marca));
        Assert.Empty((await BuscarAsync(e.Admin, solicitud, e.Marca)).Coincidencias);
        // Los mismos eventos, con las mismas fechas y los mismos autores.
        Assert.Equal(esqueleto, await EsqueletoAsync(e.Equipo.Id));

        // Una constancia por cada cosa borrada, con quién y dónde.
        var detalle = await (await e.Admin.GetAsync($"/api/supresiones/{solicitud}", Ct)).LeerAsync<SupresionDetalleDto>();
        Assert.Equal(hallado.Coincidencias.Count + 2, detalle.Constancia.Count);
        Assert.All(detalle.Constancia, c => Assert.Equal(api.Datos.Admin.Nombre, c.AutorNombre));
        Assert.Contains(detalle.Constancia, c => c.Lugar == "Diagnóstico" && c.RegistroId == e.EtapaId);
        Assert.Contains(detalle.Constancia, c => c.Lugar == "Archivo" && c.RegistroId == e.AdjuntoId);
        Assert.Contains(detalle.Constancia, c => c.Lugar == "Cuenta" && c.RegistroId == e.Persona.Id);
        Assert.True(detalle.Solicitud.CuentaBorrada);
    }

    /// <summary>La app y el PDF siguen leyendo el historial, con la marca donde estaba el dato.</summary>
    [Fact]
    public async Task El_historial_el_pdf_y_los_archivos_dicen_que_hubo_un_dato_borrado()
    {
        var e = await PrepararAsync();
        var solicitud = await SolicitarAsync(e.Admin);
        await TacharAsync(e.Admin, solicitud, e.Marca, (await BuscarAsync(e.Admin, solicitud, e.Marca)).Coincidencias);
        await e.Admin.PostAsJsonAsync($"/api/supresiones/{solicitud}/cuenta", new { usuarioId = e.Persona.Id, confirmo = true }, Ct);
        await e.Admin.PostAsJsonAsync($"/api/supresiones/{solicitud}/archivos/{e.AdjuntoId}/borrar", new { confirmo = true }, Ct);

        foreach (var ruta in new[] { $"/api/equipos/{e.Equipo.Id}", $"/api/equipos/{e.Equipo.Id}/historial?tamano=100", $"/api/equipos/{e.Equipo.Id}/historial.pdf", $"/api/servicios/{e.ServicioId}/orden.pdf" })
        {
            var respuesta = await e.Admin.GetAsync(ruta, Ct);
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            var texto = (await Pdf.TextoDeRespuestaAsync(respuesta)).ReplaceLineEndings(" ");
            Assert.Contains("personal borrado]", texto);
            Assert.DoesNotContain(e.Marca, texto, StringComparison.OrdinalIgnoreCase);
        }

        var servicio = await e.Admin.GetAsync($"/api/servicios/{e.ServicioId}", Ct);
        Assert.Contains("\"borrada\":true", await servicio.Content.ReadAsStringAsync(Ct));
        var archivos = await (await e.Admin.GetAsync($"/api/supresiones/{solicitud}/archivos?equipo={e.Equipo.CodigoQr}", Ct)).LeerAsync<List<ArchivoDeEquipoDto>>();
        Assert.Equal([e.AdjuntoId], archivos.Where(a => a.Borrado).Select(a => a.Id));
        Assert.Equal(2, archivos.Count);
        var imagen = await e.Admin.GetAsync($"/api/supresiones/{solicitud}/archivos/{e.AdjuntoId}/contenido", Ct);
        Assert.Equal("image/png", imagen.Content.Headers.ContentType!.MediaType);
        Assert.Equal(ServicioSupresiones.ArchivoBorrado, await imagen.Content.ReadAsByteArrayAsync(Ct));
    }

    /// <summary>La ficha dice que la foto se borró: quien usa un lector de pantalla no lee lo que hay en la imagen.</summary>
    [Fact]
    public async Task La_ficha_dice_que_la_foto_se_borro()
    {
        var e = await PrepararAsync();
        await using (var db = api.Datos.NuevoContexto())
        {
            await db.Set<FichaTecnica>().Where(f => f.EquipoId == e.Equipo.Id).ExecuteUpdateAsync(s => s.SetProperty(f => f.FotoAdjuntoId, e.AdjuntoId), Ct);
        }

        async Task<(bool, bool)> FotoAsync()
        {
            var equipo = await (await e.Admin.GetAsync($"/api/equipos/{e.Equipo.Id}", Ct)).LeerAsync<EquipoDto>();
            return (equipo.TieneFoto, equipo.FotoBorrada);
        }

        Assert.Equal((true, false), await FotoAsync());
        var solicitud = await SolicitarAsync(e.Admin);
        await e.Admin.PostAsJsonAsync($"/api/supresiones/{solicitud}/archivos/{e.AdjuntoId}/borrar", new { confirmo = true }, Ct);
        Assert.Equal((true, true), await FotoAsync());
    }

    /// <summary>Aun con acceso directo a la base, lo único que se puede cambiar es el fragmento, y solo con una solicitud abierta.</summary>
    [Fact]
    public async Task La_base_solo_acepta_el_tachado_con_una_solicitud_abierta()
    {
        var e = await PrepararAsync();
        var abierta = await SolicitarAsync(e.Admin);
        var cerrada = await SolicitarAsync(e.Admin);
        (await e.Admin.PostAsync($"/api/supresiones/{cerrada}/cierre?sinBorrar=true", null, Ct)).EnsureSuccessStatusCode();
        await using var conexion = await ConexionAsync();

        async Task<string?> ErrorAsync(string? solicitud, string sql)
        {
            await using var transaccion = await conexion.BeginTransactionAsync(Ct);
            await using var preparar = new NpgsqlCommand("SELECT set_config('vitae.supresion', @s, true), set_config('vitae.autor', @a, true), set_config('vitae.fragmento', @f, true)", conexion);
            preparar.Parameters.AddWithValue("s", solicitud ?? string.Empty);
            preparar.Parameters.AddWithValue("a", api.Datos.Admin.Id.ToString());
            preparar.Parameters.AddWithValue("f", e.Marca);
            await preparar.ExecuteNonQueryAsync(Ct);
            await using var comando = new NpgsqlCommand(sql, conexion);
            try
            {
                Assert.Equal(1, await comando.ExecuteNonQueryAsync(Ct));
                return null;
            }
            catch (PostgresException error)
            {
                return error.MessageText;
            }
        }

        var tachar = $"UPDATE etapa_servicio SET diagnostico = replace(diagnostico, '{e.Marca}', '{Supresion.Marca}') WHERE id = '{e.EtapaId}'";
        // El camino permitido funciona: lo demás no falla por otra razón.
        Assert.Null(await ErrorAsync(abierta.ToString(), tachar));
        foreach (var solicitud in new[] { null, Guid.NewGuid().ToString(), cerrada.ToString() })
        {
            Assert.Contains("Vitae Tech no permite", await ErrorAsync(solicitud, tachar));
        }

        foreach (var sql in new[]
        {
            $"UPDATE etapa_servicio SET fecha = fecha - interval '1 day' WHERE id = '{e.EtapaId}'",
            $"UPDATE etapa_servicio SET autor_id = '{e.Persona.Id}' WHERE id = '{e.EtapaId}'",
            // El fragmento bien tachado y, de paso, otra cosa.
            tachar.Replace("SET ", "SET fecha = now(), ", StringComparison.Ordinal),
            $"UPDATE etapa_servicio SET diagnostico = 'Otro texto' WHERE id = '{e.EtapaId}'",
            $"UPDATE etapa_servicio SET diagnostico = replace(replace(diagnostico, '{e.Marca}', '{Supresion.Marca}'), 'trajo', 'llevó') WHERE id = '{e.EtapaId}'",
            $"UPDATE etapa_servicio SET diagnostico = replace(diagnostico, 'mañana', '{Supresion.Marca}') WHERE id = '{e.EtapaId}'",
            $"DELETE FROM etapa_servicio WHERE id = '{e.EtapaId}'",
            $"DELETE FROM evento WHERE id = '{e.ServicioId}'",
            $"UPDATE evento SET fecha = now() WHERE id = '{e.ServicioId}'",
            $"UPDATE equipo SET marca = 'Otra marca' WHERE id = '{e.Equipo.Id}'",
            // Un archivo, solo por la imagen que dice que se borró.
            $"UPDATE adjunto SET contenido = 'x', sha256 = sha256('x'), tamano_guardado = 1, tamano_original = 1 WHERE id = '{e.AdjuntoId}'",
            $"DELETE FROM adjunto WHERE id = '{e.AdjuntoId}'",
            // Y la constancia no se toca.
            $"DELETE FROM supresion WHERE id = '{abierta}'",
        })
        {
            Assert.Contains("Vitae Tech no permite", await ErrorAsync(abierta.ToString(), sql));
        }

        Assert.Contains("Vitae Tech no permite", await ErrorAsync(null, $"UPDATE supresion SET limite = limite + 30 WHERE id = '{abierta}'"));
        Assert.Contains("Vitae Tech no permite", await ErrorAsync(null, $"UPDATE supresion SET usuario_id = '{e.Persona.Id}' WHERE id = '{cerrada}'"));
        // Cómo llegó no se cambia ni a mitad de un borrado.
        Assert.Contains("Vitae Tech no permite", await ErrorAsync(abierta.ToString(), $"UPDATE supresion SET medio = 'telefono' WHERE id = '{abierta}'"));
        Assert.Contains("Vitae Tech no permite", await ErrorAsync(null, $"UPDATE usuario SET datos_borrados_en = now() WHERE id = '{e.Persona.Id}'"));

        await TacharAsync(e.Admin, abierta, e.Marca, (await BuscarAsync(e.Admin, abierta, e.Marca)).Coincidencias.Take(1));
        Assert.Contains("Vitae Tech no permite", await ErrorAsync(abierta.ToString(), $"DELETE FROM supresion_registro WHERE supresion_id = '{abierta}'"));
        Assert.Contains("Vitae Tech no permite", await ErrorAsync(abierta.ToString(), $"UPDATE supresion_registro SET campo = 'otro' WHERE supresion_id = '{abierta}'"));
    }

    /// <summary>El dato no cabe en la solicitud: cómo llegó es una lista, y no hay otro campo donde escribir.</summary>
    [Fact]
    public async Task La_solicitud_no_tiene_donde_escribir_un_dato_personal()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        // Mal escrito, como el que se coló: ninguna comparación con el dato lo habría encontrado.
        const string Nombre = "Zolia";
        foreach (var medio in new object?[] { $"Lo pidió {Nombre} por correo", "", 7, null })
        {
            var rechazada = await admin.PostAsJsonAsync("/api/supresiones", new { solicitadaEn = "2026-01-05", medio }, Http.Json, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, rechazada.StatusCode);
        }

        var respuesta = await admin.PostAsJsonAsync("/api/supresiones", new { solicitadaEn = "2026-01-05", medio = "en_persona", motivo = Nombre }, Http.Json, Ct);
        var solicitud = (await respuesta.LeerAsync<SupresionDetalleDto>()).Solicitud;
        Assert.Equal(MedioSolicitud.EnPersona, solicitud.Medio);
        Assert.Empty(await DondeEstaAsync(Nombre));

        // Y por si alguien agrega otra columna: en la constancia, texto libre no hay ninguno.
        Assert.Equal(["supresion.medio", "supresion_registro.campo", "supresion_registro.tabla"], await ColumnaAsync<string>("""
            SELECT table_name || '.' || column_name FROM information_schema.columns
             WHERE table_name IN ('supresion', 'supresion_registro') AND data_type IN ('text', 'character varying', 'jsonb', 'bytea') ORDER BY 1
            """));
    }

    /// <summary>Cerrada no se vuelve a abrir: si no se borró nada, hay que decir que es a propósito.</summary>
    [Fact]
    public async Task Cerrar_sin_haber_borrado_nada_pide_confirmarlo()
    {
        var e = await PrepararAsync();
        var vacia = await SolicitarAsync(e.Admin);
        async Task<DateTimeOffset?> CerradaAsync(Guid id) =>
            (await (await e.Admin.GetAsync($"/api/supresiones/{id}", Ct)).LeerAsync<SupresionDetalleDto>()).Solicitud.AtendidaEn;

        var rechazada = await e.Admin.PostAsync($"/api/supresiones/{vacia}/cierre", null, Ct);
        Assert.Equal(HttpStatusCode.Conflict, rechazada.StatusCode);
        Assert.Contains("\"sin_borrados\"", await rechazada.Content.ReadAsStringAsync(Ct));
        Assert.Null(await CerradaAsync(vacia));
        Assert.Equal(HttpStatusCode.NoContent, (await e.Admin.PostAsync($"/api/supresiones/{vacia}/cierre?sinBorrar=true", null, Ct)).StatusCode);
        Assert.NotNull(await CerradaAsync(vacia));

        // Con algo borrado no hace falta.
        var conBorrados = await SolicitarAsync(e.Admin);
        await TacharAsync(e.Admin, conBorrados, e.Marca, (await BuscarAsync(e.Admin, conBorrados, e.Marca)).Coincidencias.Take(1));
        Assert.Equal(HttpStatusCode.NoContent, (await e.Admin.PostAsync($"/api/supresiones/{conBorrados}/cierre", null, Ct)).StatusCode);
    }

    /// <summary>La migración quita los motivos ya escritos, también del archivo de la tabla, y conserva cada solicitud.</summary>
    [Fact]
    public async Task Al_pasar_a_la_lista_los_motivos_escritos_desaparecen_del_todo()
    {
        const string Base = "vitae_medio";
        await using (var conexion = await ConexionAsync())
        {
            await using var crear = new NpgsqlCommand($"CREATE DATABASE {Base}", conexion);
            await crear.ExecuteNonQueryAsync(Ct);
        }

        var cadena = new NpgsqlConnectionStringBuilder(api.CadenaConexion) { Database = Base }.ConnectionString;
        var opciones = new DbContextOptionsBuilder<VitaeDbContext>().UseNpgsql(cadena).UseSnakeCaseNamingConvention().Options;
        await using var db = new VitaeDbContext(opciones, new Acceso.ContextoSistema());
        var migrador = db.GetService<IMigrator>();
        await migrador.MigrateAsync("Supresiones", Ct);
        async Task<List<string>> LeerAsync(string sql) => await db.Database.SqlQueryRaw<string>(sql).ToListAsync(Ct);
        async Task<bool> EnElArchivoAsync() => (await db.Database.SqlQueryRaw<bool>("""
            SELECT position('Zolia'::bytea IN pg_read_binary_file(pg_relation_filepath('supresion'))) > 0 AS "Value"
            """).ToListAsync(Ct))[0];
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO usuario (id, nombre, correo, hash_contrasena, rol, activo)
            VALUES ('00000000-0000-0000-0000-000000000001', 'Técnico Ficticio', 't@ejemplo.test', '', 'admin', true);
            INSERT INTO supresion (id, solicitada_en, limite, motivo, registrada_por, registrada_en, atendida_en, atendida_por)
            SELECT gen_random_uuid(), '2026-01-05', '2026-01-26', m, '00000000-0000-0000-0000-000000000001', now(), cerrada,
                   CASE WHEN cerrada IS NOT NULL THEN '00000000-0000-0000-0000-000000000001'::uuid END
              FROM (VALUES ('Lo pidió Zolia por correo', now()), ('Llamó Zolia', NULL), ('Vino Zolia en persona', NULL), ('Zolia Ficticia', now())) v (m, cerrada);
            CHECKPOINT;
            """, Ct);
        Assert.True(await EnElArchivoAsync());

        await migrador.MigrateAsync(cancellationToken: Ct);
        await db.Database.ExecuteSqlRawAsync("CHECKPOINT", Ct);

        Assert.Equal(["correo cerrada", "en_persona abierta", "otro_medio cerrada", "telefono abierta"], await LeerAsync("""
            SELECT medio || CASE WHEN atendida_en IS NULL THEN ' abierta' ELSE ' cerrada' END AS "Value" FROM supresion ORDER BY 1
            """));
        Assert.False(await EnElArchivoAsync());
    }

    /// <summary>El dato no queda en los registros de la API ni de PostgreSQL, ni cuando sale bien ni cuando la base falla a la mitad.</summary>
    [Fact]
    public async Task El_dato_no_queda_en_los_registros_aunque_el_borrado_falle()
    {
        var e = await PrepararAsync();
        var solicitud = await SolicitarAsync(e.Admin);
        var hallado = (await BuscarAsync(e.Admin, solicitud, e.Marca)).Coincidencias;
        var observacion = hallado.First(c => c.Campo == "observacion" && c.RegistroId == e.EtapaId);
        // Una regla que solo esta fila incumple al tacharla. El error de PostgreSQL trae la fila entera, y el diagnóstico aún tiene el dato.
        var regla = $"ck_prueba_{e.EtapaId:N}"[..40];
        await using var conexion = await ConexionAsync();
        async Task SqlAsync(string sql)
        {
            await using var comando = new NpgsqlCommand(sql, conexion);
            await comando.ExecuteNonQueryAsync(Ct);
        }

        await SqlAsync($"ALTER TABLE etapa_servicio ADD CONSTRAINT {regla} CHECK (id <> '{e.EtapaId}' OR observacion NOT LIKE '%borrado]%') NOT VALID");
        api.Registros.Empezar();
        try
        {
            Assert.Equal(HttpStatusCode.InternalServerError, (await TacharAsync(e.Admin, solicitud, e.Marca, [observacion])).StatusCode);
        }
        finally
        {
            await SqlAsync($"ALTER TABLE etapa_servicio DROP CONSTRAINT {regla}");
        }

        Assert.Equal(HttpStatusCode.NoContent, (await TacharAsync(e.Admin, solicitud, e.Marca, hallado)).StatusCode);
        var deLaApi = api.Registros.Terminar();
        var dePostgres = await api.RegistrosDePostgresAsync();

        // Control: los dos registros sí anotaron el fallo, así que se está mirando donde es.
        Assert.Contains(regla, deLaApi);
        Assert.Contains(regla, dePostgres);
        Assert.Contains("vitae_tachar_texto", deLaApi);
        Assert.DoesNotContain(e.Marca, deLaApi, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(e.Marca, dePostgres, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>La configuración que prueba lo anterior es la misma con la que corre la base de verdad.</summary>
    [Theory]
    [InlineData("docker-compose.yml")]
    [InlineData("docker-compose.e2e.yml")]
    public async Task Postgres_no_escribe_las_filas_en_sus_registros(string archivo)
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(raiz!.FullName, "VitaeTech.slnx")))
        {
            raiz = raiz.Parent;
        }

        Assert.Contains("log_error_verbosity=terse", await File.ReadAllTextAsync(Path.Combine(raiz.FullName, archivo), Ct));
    }

    [Fact]
    public async Task Una_cuenta_borrada_no_vuelve_y_lo_que_registro_sigue_siendo_suyo()
    {
        var e = await PrepararAsync();
        var sesion = await api.IniciarSesionAsync(new Usuario { Nombre = "-", Correo = $"{e.Marca.ToLowerInvariant()}@ejemplo.test" });
        var suya = api.ClienteConToken(sesion.TokenAcceso);
        Assert.Equal(HttpStatusCode.OK, (await suya.GetAsync("/api/auth/me", Ct)).StatusCode);
        var formularioViejo = await (await e.Admin.GetAsync($"/api/usuarios/{e.Persona.Id}", Ct)).LeerAsync<UsuarioDto>();
        var solicitud = await SolicitarAsync(e.Admin, e.Persona.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await e.Admin.PostAsJsonAsync($"/api/supresiones/{solicitud}/cuenta", new { usuarioId = e.Persona.Id, confirmo = true }, Ct)).StatusCode);

        // No entra, ni con la sesión que tenía abierta.
        Assert.Equal(HttpStatusCode.Unauthorized, (await suya.GetAsync("/api/auth/me", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.LoginAsync($"{e.Marca}@ejemplo.test", DatosDePrueba.Contrasena)).StatusCode);

        var borrada = await (await e.Admin.GetAsync($"/api/usuarios/{e.Persona.Id}", Ct)).LeerAsync<UsuarioDto>();
        Assert.Equal((Usuario.NombreBorrado, Usuario.CorreoBorrado(e.Persona.Id), false, false), (borrada.Nombre, borrada.Correo, borrada.Activo, borrada.TieneContrasena));
        Assert.NotNull(borrada.DatosBorradosEn);
        Assert.Empty(borrada.EmpresaIds);
        // La constancia de que autorizó se conserva.
        Assert.NotEmpty(borrada.Autorizaciones);
        await using (var db = api.Datos.NuevoContexto())
        {
            Assert.False(await db.RefreshTokens.AnyAsync(t => t.UsuarioId == e.Persona.Id, Ct));
            Assert.False(await db.Invitaciones.AnyAsync(i => i.UsuarioId == e.Persona.Id, Ct));
        }

        // Un formulario viejo no la devuelve; tampoco una invitación ni una empresa.
        var empresa = await api.Datos.CrearEmpresaAsync();
        foreach (var peticion in new[]
        {
            e.Admin.PutAsJsonAsync($"/api/usuarios/{e.Persona.Id}", new { formularioViejo.Nombre, formularioViejo.Correo, activo = true, version = formularioViejo.Version }, Ct),
            e.Admin.PutAsJsonAsync($"/api/usuarios/{e.Persona.Id}", new { formularioViejo.Nombre, formularioViejo.Correo, activo = true, version = borrada.Version }, Ct),
            e.Admin.PostAsync($"/api/usuarios/{e.Persona.Id}/invitacion", null, Ct),
            e.Admin.PutAsync($"/api/usuarios/{e.Persona.Id}/membresias/{empresa.Id}", null, Ct),
            e.Admin.DeleteAsync($"/api/usuarios/{e.Persona.Id}", Ct),
        })
        {
            var respuesta = await peticion;
            Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
            Assert.Contains("se borraron", await respuesta.Content.ReadAsStringAsync(Ct));
        }

        // Su evento sigue ahí, a su id, con el nombre que lo reemplaza.
        var historial = await (await e.Admin.GetAsync($"/api/equipos/{e.Equipo.Id}/historial?tamano=100", Ct)).Content.ReadAsStringAsync(Ct);
        Assert.Contains($"\"autorId\":\"{e.Persona.Id}\",\"autorNombre\":\"{Usuario.NombreBorrado}\"", historial);
    }

    [Fact]
    public async Task La_cuenta_del_tecnico_no_se_borra_desde_aqui()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var solicitud = await SolicitarAsync(admin);
        var suya = new { usuarioId = api.Datos.Admin.Id, confirmo = true };
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/supresiones/{solicitud}/cuenta", suya, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync("/api/supresiones", new { solicitadaEn = "2026-01-05", medio = "correo", suya.usuarioId }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/auth/me", Ct)).StatusCode);
    }

    /// <summary>Sin decir cómo llegó, sin confirmar, sobre un campo que no es un texto o con la solicitud cerrada, no se borra nada.</summary>
    [Fact]
    public async Task Sin_el_medio_o_sin_confirmacion_no_se_borra_nada()
    {
        var e = await PrepararAsync();
        var solicitud = await SolicitarAsync(e.Admin);
        var hallado = (await BuscarAsync(e.Admin, solicitud, e.Marca)).Coincidencias;
        var ruta = $"/api/supresiones/{solicitud}";
        async Task EsAsync(HttpStatusCode esperado, Task<HttpResponseMessage> peticion) => Assert.Equal(esperado, (await peticion).StatusCode);

        await EsAsync(HttpStatusCode.BadRequest, e.Admin.PostAsJsonAsync("/api/supresiones", new { solicitadaEn = "2026-01-05", medio = (string?)null }, Ct));
        await EsAsync(HttpStatusCode.BadRequest, e.Admin.PostAsJsonAsync("/api/supresiones", new { solicitadaEn = "2999-01-05", medio = "correo" }, Ct));
        await EsAsync(HttpStatusCode.BadRequest, TacharAsync(e.Admin, solicitud, e.Marca, hallado, confirmo: false));
        await EsAsync(HttpStatusCode.BadRequest, TacharAsync(e.Admin, solicitud, e.Marca, []));
        await EsAsync(HttpStatusCode.BadRequest, TacharAsync(e.Admin, solicitud, e.Marca, [hallado[0] with { Tabla = "usuario", Campo = "correo" }]));
        await EsAsync(HttpStatusCode.BadRequest, e.Admin.PostAsJsonAsync($"{ruta}/buscar", new { fragmento = " .- " }, Ct));
        await EsAsync(HttpStatusCode.BadRequest, e.Admin.PostAsJsonAsync($"{ruta}/archivos/{e.AdjuntoId}/borrar", new { }, Ct));
        await EsAsync(HttpStatusCode.BadRequest, e.Admin.PostAsJsonAsync($"{ruta}/cuenta", new { usuarioId = e.Persona.Id }, Ct));
        // Uno que no lo tiene impide los demás: o todos, o ninguno.
        await EsAsync(HttpStatusCode.Conflict, TacharAsync(e.Admin, solicitud, e.Marca, [.. hallado, hallado[0] with { Tabla = "evento", Campo = "motivo", RegistroId = e.ServicioId }]));
        await EsAsync(HttpStatusCode.NoContent, e.Admin.PostAsync($"{ruta}/cierre?sinBorrar=true", null, Ct));
        await EsAsync(HttpStatusCode.Conflict, TacharAsync(e.Admin, solicitud, e.Marca, hallado));
        await EsAsync(HttpStatusCode.Conflict, e.Admin.PostAsJsonAsync($"{ruta}/archivos/{e.AdjuntoId}/borrar", new { confirmo = true }, Ct));
        await EsAsync(HttpStatusCode.Conflict, e.Admin.PostAsJsonAsync($"{ruta}/cuenta", new { usuarioId = e.Persona.Id, confirmo = true }, Ct));

        var otra = await SolicitarAsync(e.Admin);
        Assert.Equal(hallado.Count, (await BuscarAsync(e.Admin, otra, e.Marca)).Coincidencias.Count);
    }

    /// <summary>Quien tenía abierto un formulario de ese equipo no puede devolver el dato al guardarlo.</summary>
    [Fact]
    public async Task Un_formulario_abierto_antes_del_borrado_no_devuelve_el_dato()
    {
        var e = await PrepararAsync();
        var antes = await (await e.Admin.GetAsync($"/api/equipos/{e.Equipo.Id}", Ct)).LeerAsync<EquipoDto>();
        var solicitud = await SolicitarAsync(e.Admin);
        // Solo un texto del historial: ni la ficha ni el equipo cambian, y aun así la versión sube.
        var diagnostico = (await BuscarAsync(e.Admin, solicitud, e.Marca)).Coincidencias.Where(c => c.Campo == "diagnostico" && c.RegistroId == e.EtapaId);
        Assert.Equal(HttpStatusCode.NoContent, (await TacharAsync(e.Admin, solicitud, e.Marca, diagnostico)).StatusCode);

        var respuesta = await e.Admin.PostAsJsonAsync($"/api/equipos/{e.Equipo.Id}/correcciones", new
        {
            motivo = "Corrijo desde una pantalla vieja.",
            etapa = new { servicioId = e.ServicioId, etapa = "diagnostico", diagnostico = $"Lo trajo {e.Marca}.", solucionPropuesta = "Ninguna" },
            versionEquipo = antes.Version,
        }, Http.Json, Ct);
        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains("version_desactualizada", await respuesta.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Toda_columna_de_texto_se_puede_tachar_o_dice_por_que_no_hace_falta()
    {
        var columnas = await ColumnaAsync<string>("""
            SELECT c.table_name || '.' || c.column_name FROM information_schema.columns c JOIN information_schema.tables t USING (table_schema, table_name)
             WHERE c.table_schema = 'public' AND t.table_type = 'BASE TABLE' AND c.data_type IN ('text', 'character varying', 'jsonb')
            """);
        Assert.Equal(columnas.Except(_sinDatosPersonales).Order(), CamposConTexto.Todos.Select(c => $"{c.Tabla}.{c.Columna}").Order());
        Assert.Empty(_sinDatosPersonales.Except(columnas));
    }

    [Theory]
    [InlineData("Llamó Ana; en la ventana, ANA.", "ana", "Llamó [dato personal borrado]; en la ventana, [dato personal borrado].")]
    [InlineData("José  Pérez vino", "jose perez", "[dato personal borrado] vino")]
    [InlineData("Escribir a j.perez+pc@ejemplo.test.", "j.perez+pc@ejemplo.test", "Escribir a [dato personal borrado].")]
    [InlineData("Tel. (300) 000-0000", "(300) 000-0000", "Tel. [dato personal borrado]")]
    [InlineData("Muñoz y munoz", "MUÑOZ", "[dato personal borrado] y [dato personal borrado]")]
    [InlineData("[dato personal borrado] y otro dato", "dato", "[dato personal borrado] y otro [dato personal borrado]")]
    [InlineData("100% igual_a a%b", "a%b", "100% igual_a [dato personal borrado]")]
    public async Task Encuentra_el_dato_como_este_escrito_y_no_toca_otras_palabras(string texto, string fragmento, string esperado)
    {
        await using var conexion = await ConexionAsync();
        await using var comando = new NpgsqlCommand("SELECT vitae_tachar_texto(@t, vitae_patron(@f))", conexion);
        comando.Parameters.AddWithValue("t", texto);
        comando.Parameters.AddWithValue("f", fragmento);
        Assert.Equal(esperado, await comando.ExecuteScalarAsync(Ct));
    }

    [Fact]
    public async Task La_imagen_y_la_marca_son_las_que_acepta_la_base()
    {
        Assert.Equal(ServicioSupresiones.HuellaArchivoBorrado, Assert.Single(await ColumnaAsync<byte[]>("SELECT vitae_huella_archivo_borrado()")));
        Assert.Equal(Supresion.Marca, Assert.Single(await ColumnaAsync<string>("SELECT vitae_marca_borrado()")));
    }

    [Theory]
    [InlineData("2026-12-28", "2027-01-18")]
    [InlineData("2026-12-26", "2027-01-15")]
    [InlineData("2027-01-01", "2027-01-22")]
    public void El_limite_son_quince_dias_habiles_desde_el_siguiente(string solicitada, string limite) =>
        Assert.Equal(DateOnly.Parse(limite, null), ServicioSupresiones.LimiteDesde(DateOnly.Parse(solicitada, null)));
}
