using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Modelo del historial (Fase 3, bloque 1): filtros globales de las tablas nuevas, separación de la parte interna
/// (RNF-02) y reglas que la base de datos hace cumplir por sí sola (RNF-03, etapas, número de orden).
/// </summary>
[Collection(ColeccionApi.Nombre)]
public class HistorialModeloTests(ApiFixture api)
{
    /// <summary>Entidades sin datos de una empresa: no necesitan filtro (las administra solo el admin o la autenticación, o son públicas).</summary>
    private static readonly HashSet<Type> _sinFiltroPorDiseno =
        [typeof(Usuario), typeof(Membresia), typeof(Autenticacion.RefreshToken), typeof(Usuarios.Invitacion),
            typeof(AvisoPublicado), typeof(Autorizacion), typeof(Demo.MarcaDemo)];

    [Fact]
    public void Toda_tabla_nueva_tiene_filtro_global()
    {
        // Si alguien agrega una tabla sin filtro, esta prueba falla antes de que un cliente vea datos ajenos.
        using var db = api.Datos.NuevoContexto();
        var sinFiltro = db.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && !_sinFiltroPorDiseno.Contains(t.ClrType))
            .Where(t => t.GetDeclaredQueryFilters().Count == 0)
            .Select(t => t.ClrType.Name);

        Assert.Empty(sinFiltro);
    }

    [Fact]
    public void Ninguna_entidad_navega_hacia_lo_que_solo_ve_el_tecnico_ni_al_reves()
    {
        // RNF-02: sin navegación, nadie puede traer la parte interna, ni lo reservado de un traslado, con un Include o desde un evento.
        Type[] reservadas = [typeof(EventoInterno), typeof(TrasladoReservado)];
        using var db = api.Datos.NuevoContexto();
        var haciaReservadas = db.Model.GetEntityTypes()
            .SelectMany(t => t.GetNavigations())
            .Where(n => reservadas.Contains(n.TargetEntityType.ClrType))
            .Select(n => $"{n.DeclaringEntityType.ClrType.Name}.{n.Name}");

        Assert.Empty(haciaReservadas);
        Assert.All(reservadas, r => Assert.Empty(db.Model.FindEntityType(r)!.GetNavigations()));
    }

    [Fact]
    public async Task La_parte_interna_solo_la_ve_el_alcance_total()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var historial = await api.Datos.CrearHistorialCompletoAsync(equipo);
        var eventoId = historial.Servicio.Id;

        await using (var comoCliente = api.ContextoCon(AlcanceDatos.Empresas, cliente.Id))
        {
            // El cliente sí ve el servicio: el filtro no está simplemente roto.
            Assert.True(await comoCliente.Servicios.AnyAsync(s => s.EventoId == eventoId));
            Assert.False(await comoCliente.EventosInternos.AnyAsync(i => i.EventoId == eventoId));
        }

        await using (var sinAlcance = api.ContextoCon(AlcanceDatos.Ninguno))
        {
            Assert.False(await sinAlcance.EventosInternos.AnyAsync(i => i.EventoId == eventoId));
        }

        await using var comoAdmin = api.ContextoCon(AlcanceDatos.Total, api.Datos.Admin.Id);
        var interno = await comoAdmin.EventosInternos.SingleAsync(i => i.EventoId == eventoId);
        Assert.Equal(50_000, interno.Precio);
    }

    [Fact]
    public async Task Cada_tabla_del_historial_sigue_el_aislamiento_de_su_equipo()
    {
        var (a, equiposA) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var (_, equiposB) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, a);
        var propio = await api.Datos.CrearHistorialCompletoAsync(equiposA[0]);
        var ajeno = await api.Datos.CrearHistorialCompletoAsync(equiposB[0]);

        await using var db = api.ContextoCon(AlcanceDatos.Empresas, cliente.Id);
        var visibles = new Dictionary<string, (List<Guid> Ids, Guid Propio, Guid Ajeno)>
        {
            ["servicio"] = (await db.Servicios.Select(s => s.EventoId).ToListAsync(), propio.Servicio.Id, ajeno.Servicio.Id),
            ["etapa_servicio"] = (await db.EtapasServicio.Select(e => e.ServicioId).ToListAsync(), propio.Servicio.Id, ajeno.Servicio.Id),
            ["cambio_componente"] = (await db.CambiosComponente.Select(c => c.EventoId).ToListAsync(), propio.Cambio.Id, ajeno.Cambio.Id),
            ["correccion"] = (await db.Correcciones.Select(c => c.EventoId).ToListAsync(), propio.Correccion.Id, ajeno.Correccion.Id),
            ["correccion_dato_personal"] = (await db.CorreccionesDatoPersonal.Select(d => d.Id).ToListAsync(), propio.DatoPersonal.Id, ajeno.DatoPersonal.Id),
            ["evidencia"] = (await db.Evidencias.Select(e => e.Id).ToListAsync(), propio.Evidencia.Id, ajeno.Evidencia.Id),
            ["adjunto"] = (await db.Adjuntos.Select(x => x.Id).ToListAsync(), propio.Adjunto.Id, ajeno.Adjunto.Id),
        };

        foreach (var (tabla, (ids, idPropio, idAjeno)) in visibles)
        {
            Assert.True(ids.Contains(idPropio), $"El cliente debería ver su fila de {tabla}.");
            Assert.False(ids.Contains(idAjeno), $"El cliente no debería ver la fila de {tabla} de otra empresa.");
        }
    }

    /// <summary>RNF-03: ni saltándose la API se reescribe o se borra una fila del historial.</summary>
    [Fact]
    public async Task La_base_impide_reescribir_o_borrar_el_historial()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var h = await api.Datos.CrearHistorialCompletoAsync(equipo);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var traslado = await (await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/traslados", new
        {
            empresaId = (await api.Datos.CrearEmpresaAsync()).Id,
            motivo = "Motivo de prueba",
            diagnostico = "Diagnóstico de prueba",
            ficha = Cuerpos.Ficha(),
        }, Http.Json)).LeerAsync<Inventario.TrasladoReservadoDto>();
        var filas = new (string Tabla, string Llave, Guid Id)[]
        {
            ("servicio", "evento_id", h.Servicio.Id),
            ("etapa_servicio", "servicio_id", h.Servicio.Id),
            ("cambio_componente", "evento_id", h.Cambio.Id),
            ("correccion", "evento_id", h.Correccion.Id),
            ("correccion_dato_personal", "id", h.DatoPersonal.Id),
            ("evento_interno", "id", h.Interno.Id),
            ("evidencia", "id", h.Evidencia.Id),
            ("adjunto", "id", h.Adjunto.Id),
            ("traslado", "evento_id", traslado.Id),
            ("traslado_reservado", "evento_id", traslado.Id),
        };

        await using var db = api.Datos.NuevoContexto();
        foreach (var (tabla, llave, id) in filas)
        {
            foreach (var sql in new[] { $"UPDATE {tabla} SET {llave} = {llave} WHERE {llave} = {{0}}", $"DELETE FROM {tabla} WHERE {llave} = {{0}}" })
            {
                var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql, id));
                Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
            }
        }

        // La ficha sí se actualiza (correcciones y cambios de componente); solo su borrado está prohibido.
        var ficha = "UPDATE ficha_tecnica SET ram_gb = ram_gb WHERE equipo_id = {0}";
        Assert.Equal(1, await db.Database.ExecuteSqlRawAsync(ficha, equipo.Id));
    }

    [Fact]
    public async Task Un_servicio_terminado_se_registra_de_una_vez_con_sus_cuatro_etapas()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);

        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega);

        await using var db = api.Datos.NuevoContexto();
        var etapas = await db.EtapasServicio.Where(e => e.ServicioId == servicio.Id).Select(e => e.Etapa).ToListAsync();
        Assert.Equal(Enum.GetValues<Etapa>().Order(), etapas.Order());
    }

    [Fact]
    public async Task Las_etapas_solo_avanzan_en_orden_y_desde_ingreso()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var inicio = DateTimeOffset.UtcNow.AddHours(-5);

        // Salta Diagnóstico.
        var salto = api.Datos.NuevoServicio(await api.Datos.CrearEquipoAsync(empresa), Etapa.Ingreso, inicio);
        salto.Servicio.Etapas.Add(api.Datos.NuevaEtapa(Etapa.Tratamiento, inicio.AddHours(1)));
        await AssertRechazadoAsync(salto, PostgresErrorCodes.CheckViolation);

        // Empieza en Diagnóstico.
        var sinIngreso = api.Datos.NuevoServicio(await api.Datos.CrearEquipoAsync(empresa), Etapa.Ingreso, inicio);
        sinIngreso.Servicio.Etapas.Clear();
        sinIngreso.Servicio.Etapas.Add(api.Datos.NuevaEtapa(Etapa.Diagnostico, inicio));
        await AssertRechazadoAsync(sinIngreso, PostgresErrorCodes.CheckViolation);

        // Sin ninguna etapa.
        var vacio = api.Datos.NuevoServicio(await api.Datos.CrearEquipoAsync(empresa), Etapa.Ingreso, inicio);
        vacio.Servicio.Etapas.Clear();
        await AssertRechazadoAsync(vacio, PostgresErrorCodes.CheckViolation);

        // Diagnóstico con fecha anterior al ingreso.
        var alReves = api.Datos.NuevoServicio(await api.Datos.CrearEquipoAsync(empresa), Etapa.Ingreso, inicio);
        alReves.Servicio.Etapas.Add(api.Datos.NuevaEtapa(Etapa.Diagnostico, inicio.AddHours(-1)));
        await AssertRechazadoAsync(alReves, PostgresErrorCodes.CheckViolation);

        // La misma etapa dos veces.
        var repetida = api.Datos.NuevoServicio(await api.Datos.CrearEquipoAsync(empresa), Etapa.Ingreso, inicio);
        repetida.Servicio.Etapas.Add(api.Datos.NuevaEtapa(Etapa.Ingreso, inicio.AddHours(1)));
        await AssertRechazadoAsync(repetida, PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Una_etapa_nueva_se_agrega_despues_sin_tocar_las_anteriores()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-3));

        await using (var db = api.Datos.NuevoContexto())
        {
            var diagnostico = api.Datos.NuevaEtapa(Etapa.Diagnostico, DateTimeOffset.UtcNow.AddHours(-1));
            diagnostico.ServicioId = servicio.Id;
            db.EtapasServicio.Add(diagnostico);
            await db.SaveChangesAsync();
        }

        // Saltarse Tratamiento después tampoco se puede.
        await using (var db = api.Datos.NuevoContexto())
        {
            var entrega = api.Datos.NuevaEtapa(Etapa.Entrega, DateTimeOffset.UtcNow);
            entrega.ServicioId = servicio.Id;
            db.EtapasServicio.Add(entrega);
            await AssertCodigoAsync(() => db.SaveChangesAsync(), PostgresErrorCodes.CheckViolation);
        }
    }

    [Fact]
    public async Task Cada_etapa_lleva_exactamente_sus_campos()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var inicio = DateTimeOffset.UtcNow.AddHours(-5);

        // Ingreso con un diagnóstico.
        var ingresoConDiagnostico = api.Datos.NuevoServicio(await api.Datos.CrearEquipoAsync(empresa), Etapa.Ingreso, inicio);
        ingresoConDiagnostico.Servicio.Etapas.Single().Diagnostico = "No va aquí";
        await AssertRechazadoAsync(ingresoConDiagnostico, PostgresErrorCodes.CheckViolation);

        // Diagnóstico sin solución propuesta.
        var sinSolucion = api.Datos.NuevoServicio(await api.Datos.CrearEquipoAsync(empresa), Etapa.Diagnostico, inicio);
        sinSolucion.Servicio.Etapas.Single(e => e.Etapa == Etapa.Diagnostico).SolucionPropuesta = null;
        await AssertRechazadoAsync(sinSolucion, PostgresErrorCodes.CheckViolation);

        // Tratamiento con el porqué en blanco.
        var porqueEnBlanco = api.Datos.NuevoServicio(await api.Datos.CrearEquipoAsync(empresa), Etapa.Tratamiento, inicio);
        porqueEnBlanco.Servicio.Etapas.Single(e => e.Etapa == Etapa.Tratamiento).Motivo = "   ";
        await AssertRechazadoAsync(porqueEnBlanco, PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task Un_equipo_tiene_como_maximo_un_servicio_abierto()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        await api.Datos.CrearServicioAsync(equipo, Etapa.Diagnostico, DateTimeOffset.UtcNow.AddDays(-2));

        // Otro abierto: rechazado.
        await AssertRechazadoAsync(api.Datos.NuevoServicio(equipo, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-1)),
            PostgresErrorCodes.CheckViolation);

        // Uno ya entregado sí se puede registrar aunque haya otro abierto (el técnico anota después).
        await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega, DateTimeOffset.UtcNow.AddDays(-10));
    }

    [Fact]
    public async Task El_numero_de_orden_lo_asigna_la_base_unico_y_creciente()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var primero = await api.Datos.CrearServicioAsync(await api.Datos.CrearEquipoAsync(empresa));
        var segundo = await api.Datos.CrearServicioAsync(await api.Datos.CrearEquipoAsync(empresa));

        await using var db = api.Datos.NuevoContexto();
        var numeros = await db.Servicios.Where(s => s.EventoId == primero.Id || s.EventoId == segundo.Id)
            .OrderBy(s => s.Evento.Fecha).ThenBy(s => s.EventoId)
            .ToDictionaryAsync(s => s.EventoId, s => s.NumeroOrden);

        Assert.True(numeros[primero.Id] >= 1);
        Assert.True(numeros[segundo.Id] > numeros[primero.Id]);
    }

    [Fact]
    public async Task Un_detalle_no_puede_colgar_de_un_evento_de_otro_tipo()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        await using var db = api.Datos.NuevoContexto();
        var alta = await db.Eventos.Where(e => e.EquipoId == equipo.Id).Select(e => e.Id).SingleAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO servicio (evento_id, lo_que_busca_cliente) VALUES ({0}, 'colgado de un alta')", alta));
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    [Fact]
    public async Task La_parte_interna_cambia_solo_con_una_version_nueva_y_su_motivo()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var h = await api.Datos.CrearHistorialCompletoAsync(await api.Datos.CrearEquipoAsync(empresa));
        EventoInterno Version(int version, string? motivo, long? precio = 60_000, string? notas = null) => new()
        {
            EventoId = h.Servicio.Id,
            Version = version,
            Precio = precio,
            Notas = notas,
            MotivoCambio = motivo,
            Fecha = DateTimeOffset.UtcNow,
            AutorId = api.Datos.Admin.Id,
        };

        await AssertInternoRechazadoAsync(Version(2, motivo: null), PostgresErrorCodes.CheckViolation);
        await AssertInternoRechazadoAsync(Version(2, "Precio negativo", precio: -1), PostgresErrorCodes.CheckViolation);
        await AssertInternoRechazadoAsync(Version(2, "Sin datos", precio: null), PostgresErrorCodes.CheckViolation);
        await AssertInternoRechazadoAsync(Version(1, motivo: null), PostgresErrorCodes.UniqueViolation);

        await using var db = api.Datos.NuevoContexto();
        db.EventosInternos.Add(Version(2, "Se cobró también el transporte"));
        await db.SaveChangesAsync();
        Assert.Equal([1, 2], await db.EventosInternos.Where(i => i.EventoId == h.Servicio.Id).Select(i => i.Version).Order().ToListAsync());
    }

    [Fact]
    public async Task Un_adjunto_solo_guarda_tipos_permitidos_y_su_tamano_real()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        Adjunto Nuevo(string tipo, string? codificacion = null, int? tamano = null)
        {
            var contenido = "<svg onload=alert(1)>"u8.ToArray();
            return new Adjunto
            {
                EquipoId = equipo.Id,
                EmpresaId = equipo.EmpresaId,
                TipoContenido = tipo,
                Codificacion = codificacion,
                TamanoOriginal = contenido.Length,
                TamanoGuardado = tamano ?? contenido.Length,
                Sha256 = SHA256.HashData(contenido),
                Contenido = contenido,
                CreadoEn = DateTimeOffset.UtcNow,
                AutorId = api.Datos.Admin.Id,
            };
        }

        foreach (var invalido in new[] { Nuevo("image/svg+xml"), Nuevo("text/html"), Nuevo(Adjunto.Pdf, Adjunto.Brotli), Nuevo(Adjunto.Png, tamano: 1) })
        {
            await using var db = api.Datos.NuevoContexto();
            db.Adjuntos.Add(invalido);
            await AssertCodigoAsync(() => db.SaveChangesAsync(), PostgresErrorCodes.CheckViolation);
        }
    }

    private async Task AssertRechazadoAsync(EventoServicio servicio, string codigo)
    {
        await using var db = api.Datos.NuevoContexto();
        db.Eventos.Add(servicio);
        await AssertCodigoAsync(() => db.SaveChangesAsync(), codigo);
    }

    private async Task AssertInternoRechazadoAsync(EventoInterno interno, string codigo)
    {
        await using var db = api.Datos.NuevoContexto();
        db.EventosInternos.Add(interno);
        await AssertCodigoAsync(() => db.SaveChangesAsync(), codigo);
    }

    [Fact]
    public async Task La_base_de_datos_rechaza_corregir_un_evento_que_no_es_servicio_ni_cambio_o_de_otro_equipo()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var otro = await api.Datos.CrearEquipoAsync(empresa);
        var servicioAjeno = await api.Datos.CrearServicioAsync(otro, Etapa.Diagnostico, DateTimeOffset.UtcNow.AddDays(-1));

        foreach (var corregido in new[] { equipo.Eventos.Single().Id, servicioAjeno.Id })
        {
            await using var db = api.Datos.NuevoContexto();
            db.Eventos.Add(new EventoCorreccion
            {
                EquipoId = equipo.Id,
                EmpresaId = equipo.EmpresaId,
                Fecha = DateTimeOffset.UtcNow,
                AutorId = api.Datos.Admin.Id,
                RolAutor = Rol.Admin,
                Correccion = new Correccion
                {
                    Objetivo = ObjetivoCorreccion.Evento,
                    EventoCorregidoId = corregido,
                    Motivo = "Motivo de prueba",
                    VersionAnterior = "{}",
                    VersionNueva = "{}",
                },
            });
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.True(error.EsRestriccion("correccion_valida"), error.ToString());
        }
    }

    /// <summary>
    /// El error de PostgreSQL puede llegar solo (trigger diferido, al confirmar) o envuelto en DbUpdateException (CHECK,
    /// UNIQUE): se busca en la cadena de excepciones.
    /// </summary>
    private static async Task AssertCodigoAsync(Func<Task> accion, string codigo)
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(accion);
        var postgres = Enumerable.Repeat<Exception?>(error, 1)
            .Concat(Cadena(error))
            .OfType<PostgresException>()
            .FirstOrDefault();
        Assert.True(postgres is not null, $"Se esperaba un error de PostgreSQL y llegó: {error}");
        Assert.Equal(codigo, postgres.SqlState);
    }

    private static IEnumerable<Exception> Cadena(Exception error)
    {
        for (var actual = error.InnerException; actual is not null; actual = actual.InnerException)
        {
            yield return actual;
        }
    }
}
