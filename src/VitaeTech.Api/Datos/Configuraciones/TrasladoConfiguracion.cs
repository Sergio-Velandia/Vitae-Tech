using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos.Configuraciones;

// Las dos tablas son inmutables: lo impiden los triggers de la migración Traslado.

internal sealed class TrasladoConfiguracion : IEntityTypeConfiguration<Traslado>
{
    public void Configure(EntityTypeBuilder<Traslado> builder)
    {
        builder.ToTable("traslado", t => t.HasCheckConstraint("ck_traslado_diagnostico", "btrim(diagnostico) <> ''"));
        builder.HasKey(t => t.EventoId);
        builder.Property(t => t.Diagnostico).HasMaxLength(LimitesHistorial.Largo);
        builder.HasOne(t => t.Evento).WithOne(e => e.Traslado)
            .HasForeignKey<Traslado>(t => t.EventoId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TrasladoReservadoConfiguracion : IEntityTypeConfiguration<TrasladoReservado>
{
    public void Configure(EntityTypeBuilder<TrasladoReservado> builder)
    {
        builder.ToTable("traslado_reservado", t =>
        {
            t.HasCheckConstraint("ck_traslado_reservado_motivo", "btrim(motivo) <> ''");
            t.HasCheckConstraint("ck_traslado_reservado_empresas", "empresa_origen_id <> empresa_destino_id");
        });
        builder.HasKey(t => t.EventoId);
        builder.Property(t => t.Motivo).HasMaxLength(LimitesHistorial.Medio);
        builder.Property(t => t.DatosAnteriores).HasColumnType("jsonb");

        // Sin navegaciones en ningún sentido, como la parte interna: solo las llaves foráneas.
        builder.HasOne<EventoTraslado>().WithOne()
            .HasForeignKey<TrasladoReservado>(t => t.EventoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Empresa>().WithMany()
            .HasForeignKey(t => t.EmpresaOrigenId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Empresa>().WithMany()
            .HasForeignKey(t => t.EmpresaDestinoId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PiezaMovidaConfiguracion : IEntityTypeConfiguration<PiezaMovida>
{
    public void Configure(EntityTypeBuilder<PiezaMovida> builder)
    {
        // La vista se crea en la migración Traslado.
        builder.ToView("pieza_movida");
        builder.HasKey(p => new { p.EventoId, p.EquipoId });
    }
}
