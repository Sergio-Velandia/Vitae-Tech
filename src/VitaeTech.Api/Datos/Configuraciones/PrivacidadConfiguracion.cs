using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos.Configuraciones;

// Las dos tablas son inmutables: lo impiden los triggers de la migración AvisosYAutorizaciones.

internal sealed class AvisoPublicadoConfiguracion : IEntityTypeConfiguration<AvisoPublicado>
{
    public void Configure(EntityTypeBuilder<AvisoPublicado> builder)
    {
        builder.ToTable("aviso_publicado", t =>
        {
            t.HasCheckConstraint("ck_aviso_publicado_version", "version >= 1 AND edicion >= 1");
            // La huella dice la verdad aunque alguien escriba directo en la base.
            t.HasCheckConstraint("ck_aviso_publicado_huella",
                "huella = encode(sha256(convert_to(aviso || E'\\n' || politica, 'UTF8')), 'hex')");
            t.HasCheckConstraint("ck_aviso_publicado_primero", "version > 1 OR pide_aceptar");
        });
        builder.HasKey(a => a.Version);
        builder.Property(a => a.Version).ValueGeneratedNever();
        builder.Property(a => a.Responsable).HasMaxLength(200);
        builder.Property(a => a.Huella).HasMaxLength(64);
    }
}

internal sealed class AutorizacionConfiguracion : IEntityTypeConfiguration<Autorizacion>
{
    public void Configure(EntityTypeBuilder<Autorizacion> builder)
    {
        builder.ToTable("autorizacion", t =>
            t.HasCheckConstraint("ck_autorizacion_medio", Restricciones.ValoresPermitidos<MedioAutorizacion>("medio")));
        builder.HasKey(a => a.Id);
        // Repetir la misma no agrega nada.
        builder.HasIndex(a => new { a.UsuarioId, a.VersionAviso, a.Medio }).IsUnique();
        builder.HasOne<Usuario>().WithMany(u => u.Autorizaciones)
            .HasForeignKey(a => a.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AvisoPublicado>().WithMany()
            .HasForeignKey(a => a.VersionAviso).OnDelete(DeleteBehavior.Restrict);
    }
}
