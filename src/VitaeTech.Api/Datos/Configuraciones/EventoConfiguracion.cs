using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos.Configuraciones;

/// <summary>
/// Una sola tabla para todos los tipos de evento (TPH), con la columna tipo como discriminador. Servicio, cambio de
/// componente y corrección guardan su detalle en su propia tabla (ver HistorialConfiguracion).
/// </summary>
internal sealed class EventoConfiguracion : IEntityTypeConfiguration<Evento>
{
    public const int LargoMotivo = 500;

    public void Configure(EntityTypeBuilder<Evento> builder)
    {
        builder.ToTable("evento", t =>
        {
            t.HasCheckConstraint("ck_evento_tipo", Restricciones.ValoresPermitidos<TipoEvento>("tipo"));
            t.HasCheckConstraint("ck_evento_rol_autor", Restricciones.ValoresPermitidos<Rol>("rol_autor"));
            t.HasCheckConstraint("ck_evento_motivo",
                "tipo NOT IN ('rechazo', 'baja') OR (motivo IS NOT NULL AND length(btrim(motivo)) > 0)");
        });
        builder.HasKey(e => e.Id);
        builder.HasDiscriminator(e => e.Tipo)
            .HasValue<EventoAlta>(TipoEvento.Alta)
            .HasValue<EventoConfirmacion>(TipoEvento.Confirmacion)
            .HasValue<EventoRechazo>(TipoEvento.Rechazo)
            .HasValue<EventoBaja>(TipoEvento.Baja)
            .HasValue<EventoServicio>(TipoEvento.Servicio)
            .HasValue<EventoCambioComponente>(TipoEvento.CambioComponente)
            .HasValue<EventoCorreccion>(TipoEvento.Correccion)
            .HasValue<EventoTraslado>(TipoEvento.Traslado);
        builder.HasIndex(e => new { e.EquipoId, e.Fecha });

        builder.HasOne(e => e.Equipo).WithMany(eq => eq.Eventos)
            .HasForeignKey(e => e.EquipoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Empresa>().WithMany()
            .HasForeignKey(e => e.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(e => e.AutorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class EventoAltaConfiguracion : IEntityTypeConfiguration<EventoAlta>
{
    public void Configure(EntityTypeBuilder<EventoAlta> builder) =>
        builder.Property(e => e.QueLePasa).HasMaxLength(LimitesHistorial.Largo);
}

internal sealed class EventoConfirmacionConfiguracion : IEntityTypeConfiguration<EventoConfirmacion>
{
    public void Configure(EntityTypeBuilder<EventoConfirmacion> builder) =>
        builder.Property(e => e.VersionAnterior).HasColumnType("jsonb");
}

// Rechazo y baja comparten la columna motivo.
internal sealed class EventoRechazoConfiguracion : IEntityTypeConfiguration<EventoRechazo>
{
    public void Configure(EntityTypeBuilder<EventoRechazo> builder) =>
        builder.Property(e => e.Motivo).HasColumnName("motivo").HasMaxLength(EventoConfiguracion.LargoMotivo);
}

internal sealed class EventoBajaConfiguracion : IEntityTypeConfiguration<EventoBaja>
{
    public void Configure(EntityTypeBuilder<EventoBaja> builder) =>
        builder.Property(e => e.Motivo).HasColumnName("motivo").HasMaxLength(EventoConfiguracion.LargoMotivo);
}
