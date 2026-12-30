using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Cada registro es de la empresa que tenía el equipo cuando pasó. Aquí el equipo cambia de empresa directamente en la base: el
/// traslado por la API lleva sus propias pruebas.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public sealed class EmpresaDelHistorialTests(ApiFixture api)
{
    [Fact]
    public async Task Al_cambiar_de_empresa_la_nueva_no_recibe_lo_anterior_y_la_anterior_pierde_el_acceso()
    {
        var (anterior, nueva, equipo) = await EquipoDeDosEmpresasAsync();
        var deLaAnterior = await ClienteDeAsync(anterior);
        var deLaNueva = await ClienteDeAsync(nueva);
        var deLasDos = await ClienteDeAsync(anterior, nueva);
        var viejo = await api.Datos.CrearHistorialCompletoAsync(equipo);
        Assert.Equal(Ids(viejo), await VisiblesAsync(deLaAnterior, equipo.Id));

        await CambiarDeEmpresaAsync(equipo, nueva);
        var reciente = await api.Datos.CrearHistorialCompletoAsync(equipo);

        Assert.Empty(await VisiblesAsync(deLaAnterior, equipo.Id));
        Assert.Equal(Ids(reciente), await VisiblesAsync(deLaNueva, equipo.Id));
        // Quien está en las dos empresas ve solo lo de la que tiene el equipo.
        Assert.Equal(Ids(reciente), await VisiblesAsync(deLasDos, equipo.Id));

        // Si vuelve, la anterior recupera lo suyo, no lo del periodo intermedio.
        await CambiarDeEmpresaAsync(equipo, anterior);
        Assert.Equal(Ids(viejo), await VisiblesAsync(deLaAnterior, equipo.Id));
        Assert.Empty(await VisiblesAsync(deLaNueva, equipo.Id));
    }

    [Fact]
    public async Task Las_rutas_del_historial_siguen_a_la_empresa_de_cada_registro()
    {
        var (anterior, nueva, equipo) = await EquipoDeDosEmpresasAsync();
        var http = new Dictionary<Empresa, HttpClient>
        {
            [anterior] = await api.ClienteComoAsync(await ClienteDeAsync(anterior)),
            [nueva] = await api.ClienteComoAsync(await ClienteDeAsync(nueva)),
        };
        var viejo = await api.Datos.CrearHistorialCompletoAsync(equipo);
        var registros = new[] { $"/api/servicios/{viejo.Servicio.Id}", $"/api/servicios/{viejo.Servicio.Id}/orden.pdf", $"/api/evidencias/{viejo.Evidencia.Id}/contenido" };
        foreach (var ruta in registros)
        {
            Assert.Equal(HttpStatusCode.OK, (await http[anterior].GetAsync(ruta)).StatusCode);
        }

        await CambiarDeEmpresaAsync(equipo, nueva);

        foreach (var ruta in registros)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await http[anterior].GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await http[nueva].GetAsync(ruta)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await http[anterior].GetAsync($"/api/equipos/{equipo.Id}/historial")).StatusCode);
        var historial = await http[nueva].GetAsync($"/api/equipos/{equipo.Id}/historial");
        Assert.Equal(HttpStatusCode.OK, historial.StatusCode);
        Assert.Contains("\"total\":0", await historial.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        // El técnico conserva todo: el alta, el servicio, el cambio y la corrección.
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        Assert.Contains("\"total\":4", await admin.GetStringAsync($"/api/equipos/{equipo.Id}/historial"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Corregir_o_documentar_un_registro_anterior_no_lo_pasa_a_la_empresa_nueva()
    {
        var (anterior, nueva, equipo) = await EquipoDeDosEmpresasAsync();
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega, DateTimeOffset.UtcNow.AddHours(-6));
        await CambiarDeEmpresaAsync(equipo, nueva);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var correcciones = $"/api/equipos/{equipo.Id}/correcciones";

        var delServicio = await admin.PostAsJsonAsync(correcciones, new
        {
            motivo = "Faltaba un dato",
            etapa = new { servicioId = servicio.Id, etapa = "ingreso", loQueBuscaCliente = "Revisar por qué se apaga solo." },
        }, Http.Json);
        var delEquipo = await admin.PostAsync($"/api/equipos/{equipo.Id}/foto", AdjuntosTests.Foto(motivo: "Foto nueva"));
        var evidencia = await admin.PostAsync($"/api/servicios/{servicio.Id}/evidencias",
            AdjuntosTests.Formulario("foto", Imagenes.JpegConExif(80, 40, orientacion: 1), "Subida después"));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Created], [delServicio.StatusCode, evidencia.StatusCode]);
        Assert.True(delEquipo.IsSuccessStatusCode, await delEquipo.Content.ReadAsStringAsync());
        var correccionId = (await delServicio.LeerAsync<EventoHistorialDto>()).Id;
        var evidenciaId = (await evidencia.LeerAsync<EvidenciaDto>()).Id;
        await using var db = api.Datos.NuevoContexto();
        Assert.Equal(anterior.Id, await db.Eventos.Where(e => e.Id == correccionId).Select(e => e.EmpresaId).SingleAsync());
        Assert.Equal(anterior.Id, await db.Evidencias.Where(e => e.Id == evidenciaId).Select(e => e.Adjunto.EmpresaId).SingleAsync());
        var deLaFoto = await db.Eventos.Where(e => e.EquipoId == equipo.Id && e.Tipo == TipoEvento.Correccion && e.Id != correccionId)
            .Select(e => e.EmpresaId).SingleAsync();
        Assert.Equal(nueva.Id, deLaFoto);
    }

    [Fact]
    public async Task La_base_rechaza_un_registro_con_otra_empresa()
    {
        var (anterior, nueva, equipo) = await EquipoDeDosEmpresasAsync();
        await using var db = api.Datos.NuevoContexto();
        Task<int> Evento(Empresa empresa, string tipo = "baja") => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO evento (id, equipo_id, empresa_id, tipo, fecha, autor_id, rol_autor, motivo) VALUES (gen_random_uuid(), {0}, {1}, {2}, now(), {3}, 'admin', NULLIF({4}, ''))",
            equipo.Id, empresa.Id, tipo, api.Datos.Admin.Id, tipo == "baja" ? "Motivo de prueba" : "");
        Task<int> Adjunto(Empresa empresa) => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO adjunto (id, equipo_id, empresa_id, tipo_contenido, tamano_original, tamano_guardado, sha256, contenido, creado_en, autor_id) VALUES (gen_random_uuid(), {0}, {1}, 'image/png', 1, 1, sha256('x'), 'x', now(), {2})",
            equipo.Id, empresa.Id, api.Datos.Admin.Id);

        await AssertRechazadoAsync("evento_empresa", () => Evento(nueva));
        // Decir que es una corrección no basta: tiene que corregir algo de esa empresa.
        await AssertRechazadoAsync("evento_empresa", () => Evento(nueva, "correccion"));
        await AssertRechazadoAsync("adjunto_empresa", () => Adjunto(nueva));

        // Control: con la empresa que tiene el equipo, la misma inserción sí entra.
        Assert.Equal(1, await Evento(anterior));
        Assert.Equal(1, await Adjunto(anterior));

        // Y la empresa de un registro no se cambia después.
        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("UPDATE evento SET empresa_id = {0} WHERE equipo_id = {1}", nueva.Id, equipo.Id));
        Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
    }

    [Fact]
    public async Task La_base_rechaza_corregir_o_documentar_un_registro_anterior_a_nombre_de_la_empresa_nueva()
    {
        var (_, nueva, equipo) = await EquipoDeDosEmpresasAsync();
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega, DateTimeOffset.UtcNow.AddHours(-6));
        await CambiarDeEmpresaAsync(equipo, nueva);

        await using (var db = api.Datos.NuevoContexto())
        {
            db.Eventos.Add(new EventoCorreccion
            {
                EquipoId = equipo.Id,
                EmpresaId = nueva.Id,
                Fecha = DateTimeOffset.UtcNow,
                AutorId = api.Datos.Admin.Id,
                RolAutor = Rol.Admin,
                Correccion = new Correccion
                {
                    Objetivo = ObjetivoCorreccion.Evento,
                    EventoCorregidoId = servicio.Id,
                    Motivo = "Motivo de prueba",
                    VersionAnterior = "{}",
                    VersionNueva = "{}",
                },
            });
            await AssertRechazadoAsync("evento_empresa", () => db.SaveChangesAsync());
        }

        await using (var db = api.Datos.NuevoContexto())
        {
            var contenido = "contenido de prueba"u8.ToArray();
            db.Evidencias.Add(new Evidencia
            {
                ServicioId = servicio.Id,
                Tipo = TipoEvidencia.Captura,
                Descripcion = "Evidencia de prueba",
                Fecha = DateTimeOffset.UtcNow,
                AutorId = api.Datos.Admin.Id,
                Adjunto = new Adjunto
                {
                    EquipoId = equipo.Id,
                    EmpresaId = nueva.Id,
                    TipoContenido = Adjunto.Png,
                    TamanoOriginal = contenido.Length,
                    TamanoGuardado = contenido.Length,
                    Sha256 = System.Security.Cryptography.SHA256.HashData(contenido),
                    Contenido = contenido,
                    CreadoEn = DateTimeOffset.UtcNow,
                    AutorId = api.Datos.Admin.Id,
                },
            });
            await AssertRechazadoAsync("adjunto_empresa", () => db.SaveChangesAsync());
        }
    }

    private async Task<(Empresa Anterior, Empresa Nueva, Equipo Equipo)> EquipoDeDosEmpresasAsync()
    {
        var anterior = await api.Datos.CrearEmpresaAsync();
        return (anterior, await api.Datos.CrearEmpresaAsync(), await api.Datos.CrearEquipoAsync(anterior));
    }

    private async Task<Usuario> ClienteDeAsync(params Empresa[] empresas)
    {
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresas);
        return cliente;
    }

    private async Task CambiarDeEmpresaAsync(Equipo equipo, Empresa empresa)
    {
        await using var db = api.Datos.NuevoContexto();
        Assert.Equal(1, await db.Database.ExecuteSqlRawAsync("UPDATE equipo SET empresa_id = {0} WHERE id = {1}", empresa.Id, equipo.Id));
        equipo.EmpresaId = empresa.Id;
    }

    /// <summary>Todo lo que ese cliente alcanza del historial del equipo, tabla por tabla. El alta no cuenta: se comprueba aparte.</summary>
    private async Task<string[]> VisiblesAsync(Usuario cliente, Guid equipoId)
    {
        await using var db = api.ContextoCon(AlcanceDatos.Empresas, cliente.Id);
        var filas = new List<string>();
        void Sumar(string tabla, IEnumerable<Guid> ids) => filas.AddRange(ids.Select(id => $"{tabla} {id}"));
        Sumar("evento", await db.Eventos.Where(e => e.Tipo != TipoEvento.Alta).Select(e => e.Id).ToListAsync());
        Sumar("servicio", await db.Servicios.Select(s => s.EventoId).ToListAsync());
        Sumar("servicio_resumen", await db.ResumenesServicio.Where(r => r.EquipoId == equipoId).Select(r => r.ServicioId).ToListAsync());
        Sumar("etapa_servicio", await db.EtapasServicio.Select(e => e.ServicioId).Distinct().ToListAsync());
        Sumar("cambio_componente", await db.CambiosComponente.Select(c => c.EventoId).ToListAsync());
        Sumar("correccion", await db.Correcciones.Select(c => c.EventoId).ToListAsync());
        Sumar("correccion_dato_personal", await db.CorreccionesDatoPersonal.Select(d => d.Id).ToListAsync());
        Sumar("evidencia", await db.Evidencias.Select(e => e.Id).ToListAsync());
        Sumar("adjunto", await db.Adjuntos.Select(a => a.Id).ToListAsync());
        Sumar("evento_interno", await db.EventosInternos.Select(i => i.Id).ToListAsync());
        return [.. filas.Order(StringComparer.Ordinal)];
    }

    private static string[] Ids(HistorialDePrueba h) =>
        [.. new[]
        {
            $"evento {h.Servicio.Id}", $"evento {h.Cambio.Id}", $"evento {h.Correccion.Id}", $"servicio {h.Servicio.Id}",
            $"servicio_resumen {h.Servicio.Id}", $"etapa_servicio {h.Servicio.Id}", $"cambio_componente {h.Cambio.Id}",
            $"correccion {h.Correccion.Id}", $"correccion_dato_personal {h.DatoPersonal.Id}", $"evidencia {h.Evidencia.Id}",
            $"adjunto {h.Adjunto.Id}",
        }.Order(StringComparer.Ordinal)];

    /// <summary>El trigger es diferido: el error llega solo, al confirmar, o envuelto por EF.</summary>
    private static async Task AssertRechazadoAsync(string restriccion, Func<Task> accion)
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(accion);
        var postgres = error as PostgresException ?? error.InnerException as PostgresException;
        Assert.True(postgres is not null, error.ToString());
        Assert.Equal((PostgresErrorCodes.CheckViolation, restriccion), (postgres.SqlState, postgres.ConstraintName));
    }
}
