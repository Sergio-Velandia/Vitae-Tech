using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos.Configuraciones;

internal sealed class SupresionConfiguracion : IEntityTypeConfiguration<Supresion>
{
    public void Configure(EntityTypeBuilder<Supresion> builder)
    {
        builder.ToTable("supresion", t =>
        {
            t.HasCheckConstraint("ck_supresion_medio", Restricciones.ValoresPermitidos<MedioSolicitud>("medio"));
            t.HasCheckConstraint("ck_supresion_limite", "limite > solicitada_en");
            t.HasCheckConstraint("ck_supresion_atendida", "(atendida_en IS NULL) = (atendida_por IS NULL)");
        });
        builder.HasKey(s => s.Id);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(s => s.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(s => s.RegistradaPor).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(s => s.AtendidaPor).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RegistroSupresionConfiguracion : IEntityTypeConfiguration<RegistroSupresion>
{
    public void Configure(EntityTypeBuilder<RegistroSupresion> builder)
    {
        builder.ToTable("supresion_registro");
        builder.HasKey(r => r.Id);
        // Las escribe un trigger, no la API.
        builder.Property(r => r.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(r => r.Fecha).HasDefaultValueSql("now()");
        builder.Property(r => r.Tabla).HasMaxLength(63);
        builder.Property(r => r.Campo).HasMaxLength(63);
        builder.HasOne<Supresion>().WithMany(s => s.Registros).HasForeignKey(r => r.SupresionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(r => r.AutorId).OnDelete(DeleteBehavior.Restrict);
    }
}
