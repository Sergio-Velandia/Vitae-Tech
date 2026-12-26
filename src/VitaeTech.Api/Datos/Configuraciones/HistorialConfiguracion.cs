using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos.Configuraciones;

// Tablas del historial (Fase 3). Cada detalle se une 1 a 1 a su fila de evento (la llave es evento_id) y ninguna fila
// se modifica ni se borra: lo impiden los triggers de la migración Historial.

/// <summary>Largo máximo de los textos del historial (los mismos límites valida la API).</summary>
public static class LimitesHistorial
{
    public const int Corto = 200;
    public const int Medio = 500;
    public const int Largo = 4000;

    /// <summary>Secuencia de PostgreSQL que numera las órdenes de servicio.</summary>
    public const string SecuenciaNumeroOrden = "servicio_numero_orden_seq";
}

internal static class Textos
{
    /// <summary>"columna IS NULL OR btrim(columna) &lt;&gt; ''": un texto opcional, si viene, no puede estar en blanco.</summary>
    public static string NoVacioSiExiste(params string[] columnas) =>
        string.Join(" AND ", columnas.Select(c => $"({c} IS NULL OR btrim({c}) <> '')"));
}

internal sealed class ServicioConfiguracion : IEntityTypeConfiguration<Servicio>
{
    public void Configure(EntityTypeBuilder<Servicio> builder)
    {
        builder.ToTable("servicio", t =>
            t.HasCheckConstraint("ck_servicio_lo_que_busca_cliente", "btrim(lo_que_busca_cliente) <> ''"));
        builder.HasKey(s => s.EventoId);

        builder.Property(s => s.NumeroOrden).HasDefaultValueSql($"nextval('{LimitesHistorial.SecuenciaNumeroOrden}')");
        builder.HasIndex(s => s.NumeroOrden).IsUnique();
        builder.Property(s => s.LoQueBuscaCliente).HasMaxLength(LimitesHistorial.Largo);

        builder.HasOne(s => s.Evento).WithOne(e => e.Servicio)
            .HasForeignKey<Servicio>(s => s.EventoId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ResumenServicioConfiguracion : IEntityTypeConfiguration<ResumenServicio>
{
    public void Configure(EntityTypeBuilder<ResumenServicio> builder)
    {
        // La vista se crea en la migración BusquedaYUltimoServicio y recibe empresa_id en EmpresaEnElHistorial.
        builder.ToView("servicio_resumen");
        builder.HasKey(r => r.ServicioId);
        builder.HasOne(r => r.Equipo).WithMany().HasForeignKey(r => r.EquipoId);
    }
}

internal sealed class EtapaServicioConfiguracion : IEntityTypeConfiguration<EtapaServicio>
{
    public void Configure(EntityTypeBuilder<EtapaServicio> builder)
    {
        builder.ToTable("etapa_servicio", t =>
        {
            t.HasCheckConstraint("ck_etapa_servicio_etapa", Restricciones.ValoresPermitidos<Etapa>("etapa"));
            // Cada etapa lleva exactamente sus campos: diagnóstico y solución en Diagnóstico; lo que se hizo y por qué en
            // Tratamiento. La observación es libre.
            t.HasCheckConstraint("ck_etapa_servicio_campos",
                "(etapa = 'diagnostico') = (diagnostico IS NOT NULL) AND (etapa = 'diagnostico') = (solucion_propuesta IS NOT NULL)"
                + " AND (etapa = 'tratamiento') = (lo_que_se_hizo IS NOT NULL) AND (etapa = 'tratamiento') = (motivo IS NOT NULL)");
            t.HasCheckConstraint("ck_etapa_servicio_textos",
                Textos.NoVacioSiExiste("diagnostico", "solucion_propuesta", "lo_que_se_hizo", "motivo", "observacion"));
        });
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => new { e.ServicioId, e.Etapa }).IsUnique();

        builder.Property(e => e.Diagnostico).HasMaxLength(LimitesHistorial.Largo);
        builder.Property(e => e.SolucionPropuesta).HasMaxLength(LimitesHistorial.Largo);
        builder.Property(e => e.LoQueSeHizo).HasMaxLength(LimitesHistorial.Largo);
        builder.Property(e => e.Motivo).HasMaxLength(LimitesHistorial.Largo);
        builder.Property(e => e.Observacion).HasMaxLength(LimitesHistorial.Largo);

        builder.HasOne(e => e.Servicio).WithMany(s => s.Etapas)
            .HasForeignKey(e => e.ServicioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(e => e.AutorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CambioComponenteConfiguracion : IEntityTypeConfiguration<CambioComponente>
{
    public void Configure(EntityTypeBuilder<CambioComponente> builder)
    {
        builder.ToTable("cambio_componente", t =>
        {
            t.HasCheckConstraint("ck_cambio_componente_clase", Restricciones.ValoresPermitidos<ClaseCambio>("clase"));
            t.HasCheckConstraint("ck_cambio_componente_campo_ficha",
                "campo_ficha IS NULL OR " + Restricciones.ValoresPermitidos<CampoFicha>("campo_ficha"));
            t.HasCheckConstraint("ck_cambio_componente_antes_o_despues", "antes IS NOT NULL OR despues IS NOT NULL");
            t.HasCheckConstraint("ck_cambio_componente_textos",
                "btrim(componente) <> '' AND " + Textos.NoVacioSiExiste("antes", "despues"));
        });
        builder.HasKey(c => c.EventoId);

        builder.Property(c => c.Componente).HasMaxLength(LimitesHistorial.Corto);
        builder.Property(c => c.Antes).HasMaxLength(LimitesHistorial.Medio);
        builder.Property(c => c.Despues).HasMaxLength(LimitesHistorial.Medio);

        builder.HasOne(c => c.Evento).WithOne(e => e.Cambio)
            .HasForeignKey<CambioComponente>(c => c.EventoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Servicio).WithMany(s => s.Cambios)
            .HasForeignKey(c => c.ServicioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Equipo>().WithMany()
            .HasForeignKey(c => c.EquipoOrigenId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Equipo>().WithMany()
            .HasForeignKey(c => c.EquipoDestinoId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CorreccionConfiguracion : IEntityTypeConfiguration<Correccion>
{
    public void Configure(EntityTypeBuilder<Correccion> builder)
    {
        builder.ToTable("correccion", t =>
        {
            t.HasCheckConstraint("ck_correccion_objetivo", Restricciones.ValoresPermitidos<ObjetivoCorreccion>("objetivo"));
            t.HasCheckConstraint("ck_correccion_evento_corregido", "(objetivo = 'evento') = (evento_corregido_id IS NOT NULL)");
            t.HasCheckConstraint("ck_correccion_motivo", "btrim(motivo) <> ''");
        });
        builder.HasKey(c => c.EventoId);

        builder.Property(c => c.Motivo).HasMaxLength(LimitesHistorial.Medio);
        builder.Property(c => c.VersionAnterior).HasColumnType("jsonb");
        builder.Property(c => c.VersionNueva).HasColumnType("jsonb");

        builder.HasOne(c => c.Evento).WithOne(e => e.Correccion)
            .HasForeignKey<Correccion>(c => c.EventoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.EventoCorregido).WithMany()
            .HasForeignKey(c => c.EventoCorregidoId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CorreccionDatoPersonalConfiguracion : IEntityTypeConfiguration<CorreccionDatoPersonal>
{
    public void Configure(EntityTypeBuilder<CorreccionDatoPersonal> builder)
    {
        builder.ToTable("correccion_dato_personal", t =>
            t.HasCheckConstraint("ck_correccion_dato_personal_campo", $"campo IN ('{CorreccionDatoPersonal.CampoAsignadoA}')"));
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Campo).HasMaxLength(50);
        builder.Property(d => d.ValorAnterior).HasMaxLength(LimitesFicha.Corto);
        builder.Property(d => d.ValorNuevo).HasMaxLength(LimitesFicha.Corto);

        builder.HasOne(d => d.Correccion).WithMany(c => c.DatosPersonales)
            .HasForeignKey(d => d.CorreccionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class EventoInternoConfiguracion : IEntityTypeConfiguration<EventoInterno>
{
    public void Configure(EntityTypeBuilder<EventoInterno> builder)
    {
        builder.ToTable("evento_interno", t =>
        {
            t.HasCheckConstraint("ck_evento_interno_version", "version >= 1");
            t.HasCheckConstraint("ck_evento_interno_motivo_cambio", "version = 1 OR (motivo_cambio IS NOT NULL AND btrim(motivo_cambio) <> '')");
            t.HasCheckConstraint("ck_evento_interno_precio", "precio IS NULL OR precio >= 0");
            t.HasCheckConstraint("ck_evento_interno_minutos", "minutos_invertidos IS NULL OR minutos_invertidos >= 0");
            t.HasCheckConstraint("ck_evento_interno_con_datos",
                "notas IS NOT NULL OR precio IS NOT NULL OR minutos_invertidos IS NOT NULL");
            t.HasCheckConstraint("ck_evento_interno_textos", Textos.NoVacioSiExiste("notas"));
        });
        builder.HasKey(i => i.Id);
        builder.HasIndex(i => new { i.EventoId, i.Version }).IsUnique();

        builder.Property(i => i.Notas).HasMaxLength(LimitesHistorial.Largo);
        builder.Property(i => i.MotivoCambio).HasMaxLength(LimitesHistorial.Medio);

        // Sin navegaciones en ningún sentido (RNF-02): solo las llaves foráneas.
        builder.HasOne<Evento>().WithMany()
            .HasForeignKey(i => i.EventoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(i => i.AutorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class EvidenciaConfiguracion : IEntityTypeConfiguration<Evidencia>
{
    public void Configure(EntityTypeBuilder<Evidencia> builder)
    {
        builder.ToTable("evidencia", t =>
        {
            t.HasCheckConstraint("ck_evidencia_tipo", Restricciones.ValoresPermitidos<TipoEvidencia>("tipo"));
            t.HasCheckConstraint("ck_evidencia_textos", Textos.NoVacioSiExiste("descripcion"));
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Descripcion).HasMaxLength(LimitesHistorial.Medio);

        builder.HasOne(e => e.Servicio).WithMany(s => s.Evidencias)
            .HasForeignKey(e => e.ServicioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Adjunto).WithOne()
            .HasForeignKey<Evidencia>(e => e.AdjuntoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(e => e.AutorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AdjuntoConfiguracion : IEntityTypeConfiguration<Adjunto>
{
    public void Configure(EntityTypeBuilder<Adjunto> builder)
    {
        builder.ToTable("adjunto", t =>
        {
            t.HasCheckConstraint("ck_adjunto_tipo_contenido",
                $"tipo_contenido IN ({string.Join(", ", Adjunto.TiposPermitidos.Select(v => $"'{v}'"))})");
            t.HasCheckConstraint("ck_adjunto_codificacion",
                $"codificacion IS NULL OR (codificacion = '{Adjunto.Brotli}' AND tipo_contenido = '{Adjunto.Texto}')");
            t.HasCheckConstraint("ck_adjunto_tamano",
                "tamano_original > 0 AND tamano_guardado = octet_length(contenido)");
            t.HasCheckConstraint("ck_adjunto_sha256", "octet_length(sha256) = 32");
        });
        builder.HasKey(a => a.Id);

        builder.Property(a => a.TipoContenido).HasMaxLength(50);
        builder.Property(a => a.Codificacion).HasMaxLength(10);

        builder.HasOne(a => a.Equipo).WithMany()
            .HasForeignKey(a => a.EquipoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Empresa>().WithMany()
            .HasForeignKey(a => a.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(a => a.AutorId).OnDelete(DeleteBehavior.Restrict);
    }
}
