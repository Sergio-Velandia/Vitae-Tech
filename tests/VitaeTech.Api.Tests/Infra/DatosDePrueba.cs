using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>Crea datos ficticios directamente en la base (con alcance de sistema), con nombres únicos por prueba.</summary>
public sealed class DatosDePrueba(Func<VitaeDbContext> crearContexto)
{
    public const string Contrasena = "contrasena-de-prueba-larga";

    private static readonly PasswordHasher<Usuario> _hasher = new();

    // Un hash calculado una sola vez: PBKDF2 es lento a propósito y las pruebas crean muchos usuarios.
    private static readonly Lazy<string> _hashContrasena = new(() => _hasher.HashPassword(null!, Contrasena));

    /// <summary>Admin compartido por todas las pruebas.</summary>
    public Usuario Admin { get; private set; } = null!;

    public async Task InicializarAsync()
    {
        Admin = await CrearUsuarioAsync(Rol.Admin);
    }

    /// <summary>Un cliente ya autorizó el aviso vigente, salvo que se pida lo contrario: sin eso, la API no le responde nada.</summary>
    public async Task<Usuario> CrearUsuarioAsync(Rol rol = Rol.Cliente, bool activo = true, DateTimeOffset? datosBorradosEn = null, bool autorizado = true)
    {
        var id = Guid.NewGuid().ToString("N")[..10];
        var usuario = new Usuario
        {
            Nombre = $"Usuario {id}",
            Correo = $"u-{id}@pruebas.test",
            Rol = rol,
            Activo = activo,
            DatosBorradosEn = datosBorradosEn,
            HashContrasena = _hashContrasena.Value,
        };
        if (datosBorradosEn is not null)
        {
            // Como la deja el borrado: la base no admite otra cosa.
            (usuario.Nombre, usuario.Correo, usuario.HashContrasena, usuario.Activo) = (Usuario.NombreBorrado, Usuario.CorreoBorrado(usuario.Id), "", false);
        }

        await using var db = crearContexto();
        db.Usuarios.Add(usuario);
        if (autorizado && rol == Rol.Cliente)
        {
            usuario.Autorizaciones.Add(new Autorizacion { VersionAviso = await VersionDelAvisoAsync(), Fecha = DateTimeOffset.UtcNow, Medio = MedioAutorizacion.AlEntrar });
        }

        await db.SaveChangesAsync();
        return usuario;
    }

    /// <summary>La versión vigente del aviso de privacidad.</summary>
    public async Task<int> VersionDelAvisoAsync()
    {
        await using var db = crearContexto();
        return await db.AvisosPublicados.MaxAsync(a => a.Version);
    }

    public async Task<Empresa> CrearEmpresaAsync(bool activa = true)
    {
        var empresa = new Empresa
        {
            Nombre = $"Empresa {Guid.NewGuid().ToString("N")[..8]}",
            Tipo = TipoEmpresa.Empresa,
            Contacto = "contacto@pruebas.test",
            Activa = activa,
        };
        await using var db = crearContexto();
        db.Empresas.Add(empresa);
        await db.SaveChangesAsync();
        return empresa;
    }

    public async Task AsignarAsync(Usuario cliente, params Empresa[] empresas)
    {
        await using var db = crearContexto();
        foreach (var empresa in empresas)
        {
            db.Membresias.Add(new Membresia { UsuarioId = cliente.Id, EmpresaId = empresa.Id });
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Un equipo con su evento de alta. Con <paramref name="conFicha"/> en false simula un equipo migrado de antes de
    /// la ficha técnica. <paramref name="ajustar"/> cambia sus datos antes de guardarlo.
    /// </summary>
    public async Task<Equipo> CrearEquipoAsync(Empresa empresa, EstadoEquipo estado = EstadoEquipo.Activo, Usuario? registradoPor = null,
        bool conFicha = true, Action<Equipo>? ajustar = null)
    {
        var autor = registradoPor ?? Admin;
        var equipo = new Equipo
        {
            EmpresaId = empresa.Id,
            CodigoQr = $"QR-{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}",
            Tipo = TipoEquipo.Portatil,
            Marca = "Marca de prueba",
            Modelo = "Modelo de prueba",
            Serial = Guid.NewGuid().ToString("N")[..10],
            Estado = estado,
            RegistradoPor = autor.Id,
            RegistradoEn = DateTimeOffset.UtcNow.AddMinutes(-5),
            Ficha = !conFicha ? null : new FichaTecnica
            {
                Procesador = "Procesador de prueba",
                RamGb = 8,
                AlmacenamientoTipo = TipoAlmacenamiento.Ssd,
                AlmacenamientoGb = 256,
                SistemaOperativo = "Sistema de prueba",
                VersionSo = "1.0",
                UsoPrincipal = "Pruebas",
                AsignadoA = "Área de pruebas",
            },
        };
        ajustar?.Invoke(equipo);
        equipo.Eventos.Add(new EventoAlta { EmpresaId = empresa.Id, Fecha = equipo.RegistradoEn, AutorId = autor.Id, RolAutor = autor.Rol });
        await using var db = crearContexto();
        db.Equipos.Add(equipo);
        await db.SaveChangesAsync();
        return equipo;
    }

    /// <summary>Una empresa con <paramref name="cantidad"/> equipos.</summary>
    public async Task<(Empresa Empresa, List<Equipo> Equipos)> CrearEmpresaConEquiposAsync(int cantidad = 2, bool activa = true)
    {
        var empresa = await CrearEmpresaAsync(activa);
        var equipos = new List<Equipo>();
        for (var i = 0; i < cantidad; i++)
        {
            equipos.Add(await CrearEquipoAsync(empresa));
        }

        return (empresa, equipos);
    }

    /// <summary>Guarda la versión siguiente de la parte interna de un evento.</summary>
    public async Task<EventoInterno> AgregarParteInternaAsync(Guid eventoId, string? notas, long? precio, int? minutos,
        string? motivoCambio = null)
    {
        await using var db = crearContexto();
        var vigente = await db.EventosInternos.IgnoreQueryFilters().Where(i => i.EventoId == eventoId).MaxAsync(i => (int?)i.Version) ?? 0;
        var interno = new EventoInterno
        {
            EventoId = eventoId,
            Version = vigente + 1,
            Notas = notas,
            Precio = precio,
            MinutosInvertidos = minutos,
            MotivoCambio = vigente == 0 ? null : motivoCambio ?? "Ajuste de prueba",
            Fecha = DateTimeOffset.UtcNow,
            AutorId = Admin.Id,
        };
        db.EventosInternos.Add(interno);
        await db.SaveChangesAsync();
        return interno;
    }

    /// <summary>Un servicio guardado, con sus etapas desde Ingreso hasta <paramref name="hasta"/>.</summary>
    public async Task<EventoServicio> CrearServicioAsync(Equipo equipo, Etapa hasta = Etapa.Ingreso, DateTimeOffset? inicio = null)
    {
        var servicio = NuevoServicio(equipo, hasta, inicio ?? DateTimeOffset.UtcNow.AddMinutes(-4));
        await using var db = crearContexto();
        db.Eventos.Add(servicio);
        await db.SaveChangesAsync();
        return servicio;
    }

    /// <summary>Un servicio sin guardar, con sus etapas desde Ingreso hasta <paramref name="hasta"/>, una hora entre cada una.</summary>
    public EventoServicio NuevoServicio(Equipo equipo, Etapa hasta, DateTimeOffset inicio)
    {
        var evento = new EventoServicio
        {
            EquipoId = equipo.Id,
            EmpresaId = equipo.EmpresaId,
            Fecha = inicio,
            AutorId = Admin.Id,
            RolAutor = Rol.Admin,
            Servicio = new Servicio { LoQueBuscaCliente = "Lo que busca el cliente (prueba)" },
        };
        foreach (var etapa in Enum.GetValues<Etapa>().Where(e => e <= hasta))
        {
            evento.Servicio.Etapas.Add(NuevaEtapa(etapa, inicio.AddHours((int)etapa)));
        }

        return evento;
    }

    /// <summary>Una etapa con exactamente los campos que exige la base para esa etapa.</summary>
    public EtapaServicio NuevaEtapa(Etapa etapa, DateTimeOffset fecha) => new()
    {
        Etapa = etapa,
        Fecha = fecha,
        AutorId = Admin.Id,
        Diagnostico = etapa == Etapa.Diagnostico ? "Diagnóstico de prueba" : null,
        SolucionPropuesta = etapa == Etapa.Diagnostico ? "Solución de prueba" : null,
        LoQueSeHizo = etapa == Etapa.Tratamiento ? "Lo que se hizo (prueba)" : null,
        Motivo = etapa == Etapa.Tratamiento ? "Por qué (prueba)" : null,
    };

    /// <summary>
    /// Un equipo con una fila en cada tabla del historial: servicio entregado, cambio de componente, corrección con un
    /// dato personal, evidencia con su adjunto y parte interna.
    /// </summary>
    public async Task<HistorialDePrueba> CrearHistorialCompletoAsync(Equipo equipo)
    {
        var inicio = DateTimeOffset.UtcNow.AddHours(-6);
        var servicio = NuevoServicio(equipo, Etapa.Entrega, inicio);
        var cambio = new EventoCambioComponente
        {
            EquipoId = equipo.Id,
            EmpresaId = equipo.EmpresaId,
            Fecha = inicio.AddHours(2),
            AutorId = Admin.Id,
            RolAutor = Rol.Admin,
            Cambio = new CambioComponente
            {
                Servicio = servicio.Servicio,
                Clase = ClaseCambio.Hardware,
                Componente = "Memoria RAM",
                Antes = "8 GB",
                Despues = "16 GB",
                CampoFicha = CampoFicha.RamGb,
            },
        };
        var correccion = new EventoCorreccion
        {
            EquipoId = equipo.Id,
            EmpresaId = equipo.EmpresaId,
            Fecha = inicio.AddHours(4),
            AutorId = Admin.Id,
            RolAutor = Rol.Admin,
            Correccion = new Correccion
            {
                Objetivo = ObjetivoCorreccion.Evento,
                EventoCorregido = servicio,
                Motivo = "Motivo de prueba",
                VersionAnterior = """{"etapa":"diagnostico","diagnostico":"Antes"}""",
                VersionNueva = """{"etapa":"diagnostico","diagnostico":"Después"}""",
                DatosPersonales = { new CorreccionDatoPersonal { Campo = CorreccionDatoPersonal.CampoAsignadoA, ValorAnterior = "Área A", ValorNuevo = "Área B" } },
            },
        };
        var contenido = "\x89PNG\r\n\x1a\n contenido de prueba"u8.ToArray();
        var adjunto = new Adjunto
        {
            EquipoId = equipo.Id,
            EmpresaId = equipo.EmpresaId,
            TipoContenido = Adjunto.Png,
            TamanoOriginal = contenido.Length,
            TamanoGuardado = contenido.Length,
            Sha256 = SHA256.HashData(contenido),
            Contenido = contenido,
            CreadoEn = inicio.AddHours(3),
            AutorId = Admin.Id,
        };
        var evidencia = new Evidencia
        {
            Servicio = servicio.Servicio,
            Tipo = TipoEvidencia.Captura,
            Descripcion = "Evidencia de prueba",
            Adjunto = adjunto,
            Fecha = adjunto.CreadoEn,
            AutorId = Admin.Id,
        };
        var interno = new EventoInterno
        {
            EventoId = servicio.Id,
            Notas = "Nota interna de prueba",
            Precio = 50_000,
            MinutosInvertidos = 45,
            Fecha = inicio.AddHours(5),
            AutorId = Admin.Id,
        };

        await using var db = crearContexto();
        db.Eventos.AddRange(servicio, cambio, correccion);
        db.Evidencias.Add(evidencia);
        db.EventosInternos.Add(interno);
        await db.SaveChangesAsync();
        return new HistorialDePrueba(servicio, cambio, correccion, correccion.Correccion.DatosPersonales.Single(), evidencia, adjunto, interno);
    }

    public VitaeDbContext NuevoContexto() => crearContexto();
}

/// <summary>Una fila de cada tabla del historial, todas del mismo equipo.</summary>
public sealed record HistorialDePrueba(
    EventoServicio Servicio,
    EventoCambioComponente Cambio,
    EventoCorreccion Correccion,
    CorreccionDatoPersonal DatoPersonal,
    Evidencia Evidencia,
    Adjunto Adjunto,
    EventoInterno Interno);
