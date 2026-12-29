using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Usuarios;

namespace VitaeTech.Api.Datos;

/// <summary>
/// Contexto de EF Core. Aquí vive el aislamiento entre empresas (filtros globales): ningún controlador
/// filtra por empresa a mano. El alcance sale de <see cref="IContextoUsuario"/>.
/// </summary>
public class VitaeDbContext(DbContextOptions<VitaeDbContext> opciones, IContextoUsuario contextoUsuario) : DbContext(opciones)
{
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Membresia> Membresias => Set<Membresia>();
    public DbSet<Equipo> Equipos => Set<Equipo>();
    public DbSet<FichaTecnica> Fichas => Set<FichaTecnica>();
    public DbSet<Evento> Eventos => Set<Evento>();
    public DbSet<Servicio> Servicios => Set<Servicio>();
    public DbSet<EtapaServicio> EtapasServicio => Set<EtapaServicio>();
    public DbSet<CambioComponente> CambiosComponente => Set<CambioComponente>();
    public DbSet<Correccion> Correcciones => Set<Correccion>();
    public DbSet<CorreccionDatoPersonal> CorreccionesDatoPersonal => Set<CorreccionDatoPersonal>();
    public DbSet<Evidencia> Evidencias => Set<Evidencia>();
    public DbSet<Adjunto> Adjuntos => Set<Adjunto>();

    /// <summary>Lo que la empresa nueva ve de un traslado.</summary>
    public DbSet<Traslado> Traslados => Set<Traslado>();

    /// <summary>Lo que solo ve el técnico de un traslado: su filtro, como el de la parte interna, exige alcance Total.</summary>
    public DbSet<TrasladoReservado> TrasladosReservados => Set<TrasladoReservado>();

    /// <summary>Los eventos que también son de otro equipo (vista <c>pieza_movida</c>, solo lectura).</summary>
    public DbSet<PiezaMovida> PiezasMovidas => Set<PiezaMovida>();

    /// <summary>Parte interna (RNF-02): su filtro solo la deja ver con alcance Total, es decir, al admin.</summary>
    public DbSet<EventoInterno> EventosInternos => Set<EventoInterno>();

    /// <summary>
    /// La fecha vigente de un evento: la de registro, salvo que una corrección haya cambiado la fecha de la etapa que lo
    /// fecha (Ingreso para un servicio, Tratamiento para un cambio de componente). La línea de vida se ordena por ella.
    /// Es la función de PostgreSQL <c>vitae_fecha_vigente</c> (migración FechasCorregidas); solo se usa en consultas,
    /// siempre sobre eventos que ya pasaron los filtros globales.
    /// </summary>
    [DbFunction("vitae_fecha_vigente")]
    public static DateTimeOffset FechaVigente(Guid eventoId) => throw new NotSupportedException("Solo se usa en consultas.");

    /// <summary>Lo mismo, sin contar las correcciones posteriores a <paramref name="hasta"/> (null: todas cuentan).</summary>
    [DbFunction("vitae_fecha_vigente")]
    public static DateTimeOffset FechaVigente(Guid eventoId, DateTimeOffset? hasta) => throw new NotSupportedException("Solo se usa en consultas.");

    /// <summary>En qué va cada servicio (vista <c>servicio_resumen</c>, solo lectura).</summary>
    public DbSet<ResumenServicio> ResumenesServicio => Set<ResumenServicio>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Invitacion> Invitaciones => Set<Invitacion>();

    /// <summary>El aviso de privacidad y la política, por versiones. Son públicos: no llevan filtro.</summary>
    public DbSet<AvisoPublicado> AvisosPublicados => Set<AvisoPublicado>();

    /// <summary>Quién autorizó qué versión. La leen la validación de la sesión y el técnico.</summary>
    public DbSet<Autorizacion> Autorizaciones => Set<Autorizacion>();

    /// <summary>Solicitudes de borrado de datos personales y su constancia. Solo el técnico las ve.</summary>
    public DbSet<Supresion> Supresiones => Set<Supresion>();
    public DbSet<RegistroSupresion> RegistrosSupresion => Set<RegistroSupresion>();

    /// <summary>La marca de la base de la demo. En cualquier otra está vacía.</summary>
    public DbSet<MarcaDemo> MarcasDemo => Set<MarcaDemo>();

    // EF evalúa estas propiedades en cada consulta (son miembros del contexto), no al construir el modelo.
    private AlcanceDatos Alcance => contextoUsuario.Alcance;
    private Guid UsuarioActualId => contextoUsuario.UsuarioId ?? Guid.Empty;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Equipo -> Empresa es obligatoria y ambas tienen filtro. Es coherente: si un equipo es visible,
        // su empresa también lo es (mismo criterio de membresía y empresa activa).
        optionsBuilder.ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VitaeDbContext).Assembly);
        // Buscar sin distinguir tildes. Viene con PostgreSQL (contrib) y la puede crear el dueño de la base.
        modelBuilder.HasPostgresExtension("unaccent");
        modelBuilder.HasSequence<long>(Configuraciones.LimitesHistorial.SecuenciaNumeroOrden).StartsAt(1);

        // Admin (alcance Total): todo, de forma explícita.
        // Cliente (alcance Empresas): solo empresas activas donde tiene membresía, consultada en cada petición:
        // quitar una membresía corta el acceso de inmediato.
        // Cualquier otro caso (Ninguno): nada.
        modelBuilder.Entity<Empresa>().HasQueryFilter(empresa =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == empresa.Id)));

        modelBuilder.Entity<Equipo>().HasQueryFilter(equipo =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && equipo.Empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == equipo.EmpresaId)));

        // La ficha sigue exactamente el criterio de su equipo.
        modelBuilder.Entity<FichaTecnica>().HasQueryFilter(ficha =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && ficha.Equipo.Empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == ficha.Equipo.EmpresaId)));

        // Lo que le pasó a un equipo es de la empresa que lo tenía. Un cliente lo ve si esa empresa sigue teniendo el equipo:
        // al trasladarlo, la empresa nueva no recibe lo anterior y la anterior deja de verlo. Si vuelve, lo recupera.
        // Un cambio que movió una pieza es de los dos equipos: basta con que conserve uno.
        modelBuilder.Entity<Evento>().HasQueryFilter(evento =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == evento.EmpresaId)
                && Empresas.Any(e => e.Id == evento.EmpresaId && e.Activa)
                && (Equipos.Any(e => e.Id == evento.EquipoId && e.EmpresaId == evento.EmpresaId)
                    || PiezasMovidas.Any(p => p.EventoId == evento.Id))));

        modelBuilder.Entity<PiezaMovida>().HasQueryFilter(pieza =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && Equipos.Any(e => e.Id == pieza.EquipoId && e.EmpresaId == pieza.EmpresaId)));

        // Historial (Fase 3): cada detalle sigue el criterio de su evento.
        modelBuilder.Entity<Servicio>().HasQueryFilter(servicio =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && servicio.Evento.EmpresaId == servicio.Evento.Equipo.EmpresaId
                && servicio.Evento.Equipo.Empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == servicio.Evento.EmpresaId)));

        modelBuilder.Entity<ResumenServicio>().HasQueryFilter(resumen =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && resumen.EmpresaId == resumen.Equipo.EmpresaId
                && resumen.Equipo.Empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == resumen.EmpresaId)));

        modelBuilder.Entity<EtapaServicio>().HasQueryFilter(etapa =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && etapa.Servicio.Evento.EmpresaId == etapa.Servicio.Evento.Equipo.EmpresaId
                && etapa.Servicio.Evento.Equipo.Empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == etapa.Servicio.Evento.EmpresaId)));

        modelBuilder.Entity<CambioComponente>().HasQueryFilter(cambio =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && Eventos.Any(e => e.Id == cambio.EventoId)));

        modelBuilder.Entity<Correccion>().HasQueryFilter(correccion =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && Eventos.Any(e => e.Id == correccion.EventoId)));

        modelBuilder.Entity<Traslado>().HasQueryFilter(traslado =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && Eventos.Any(e => e.Id == traslado.EventoId)));

        modelBuilder.Entity<CorreccionDatoPersonal>().HasQueryFilter(dato =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && dato.Correccion.Evento.EmpresaId == dato.Correccion.Evento.Equipo.EmpresaId
                && dato.Correccion.Evento.Equipo.Empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == dato.Correccion.Evento.EmpresaId)));

        modelBuilder.Entity<Evidencia>().HasQueryFilter(evidencia =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && evidencia.Adjunto.EmpresaId == evidencia.Adjunto.Equipo.EmpresaId
                && evidencia.Adjunto.Equipo.Empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == evidencia.Adjunto.EmpresaId)));

        modelBuilder.Entity<Adjunto>().HasQueryFilter(adjunto =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && adjunto.EmpresaId == adjunto.Equipo.EmpresaId
                && adjunto.Equipo.Empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == adjunto.EmpresaId)));

        // La parte interna y lo reservado de un traslado no siguen a su equipo: solo el admin los ve (RNF-02).
        modelBuilder.Entity<EventoInterno>().HasQueryFilter(_ => Alcance == AlcanceDatos.Total);
        modelBuilder.Entity<TrasladoReservado>().HasQueryFilter(_ => Alcance == AlcanceDatos.Total);
        modelBuilder.Entity<Supresion>().HasQueryFilter(_ => Alcance == AlcanceDatos.Total);
        modelBuilder.Entity<RegistroSupresion>().HasQueryFilter(_ => Alcance == AlcanceDatos.Total);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<TipoEmpresa>().HaveConversion<ConvertidorEnumSnakeCase<TipoEmpresa>>().HaveMaxLength(20);
        configurationBuilder.Properties<Rol>().HaveConversion<ConvertidorEnumSnakeCase<Rol>>().HaveMaxLength(20);
        configurationBuilder.Properties<EstadoEquipo>().HaveConversion<ConvertidorEnumSnakeCase<EstadoEquipo>>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoEquipo>().HaveConversion<ConvertidorEnumSnakeCase<TipoEquipo>>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoAlmacenamiento>().HaveConversion<ConvertidorEnumSnakeCase<TipoAlmacenamiento>>().HaveMaxLength(20);
        configurationBuilder.Properties<EstadoFisico>().HaveConversion<ConvertidorEnumSnakeCase<EstadoFisico>>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoEvento>().HaveConversion<ConvertidorEnumSnakeCase<TipoEvento>>().HaveMaxLength(20);
        configurationBuilder.Properties<Etapa>().HaveConversion<ConvertidorEnumSnakeCase<Etapa>>().HaveMaxLength(20);
        configurationBuilder.Properties<ClaseCambio>().HaveConversion<ConvertidorEnumSnakeCase<ClaseCambio>>().HaveMaxLength(20);
        configurationBuilder.Properties<CampoFicha>().HaveConversion<ConvertidorEnumSnakeCase<CampoFicha>>().HaveMaxLength(30);
        configurationBuilder.Properties<ObjetivoCorreccion>().HaveConversion<ConvertidorEnumSnakeCase<ObjetivoCorreccion>>().HaveMaxLength(20);
        configurationBuilder.Properties<MedioAutorizacion>().HaveConversion<ConvertidorEnumSnakeCase<MedioAutorizacion>>().HaveMaxLength(30);
        configurationBuilder.Properties<MedioSolicitud>().HaveConversion<ConvertidorEnumSnakeCase<MedioSolicitud>>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoEvidencia>().HaveConversion<ConvertidorEnumSnakeCase<TipoEvidencia>>().HaveMaxLength(30);
    }
}
