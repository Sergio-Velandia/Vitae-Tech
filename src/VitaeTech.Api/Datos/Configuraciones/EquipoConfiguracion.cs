using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos.Configuraciones;

internal sealed class EquipoConfiguracion : IEntityTypeConfiguration<Equipo>
{
    public void Configure(EntityTypeBuilder<Equipo> builder)
    {
        builder.ToTable("equipo", t =>
            t.HasCheckConstraint("ck_equipo_estado", Restricciones.ValoresPermitidos<EstadoEquipo>("estado")));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.CodigoQr).HasMaxLength(100);
        builder.HasIndex(e => e.CodigoQr).IsUnique();
        builder.Property(e => e.Tipo).HasMaxLength(100);
        builder.Property(e => e.Marca).HasMaxLength(100);
        builder.Property(e => e.Modelo).HasMaxLength(100);
        builder.Property(e => e.Serial).HasMaxLength(100);
        builder.HasIndex(e => e.EmpresaId);

        builder.HasOne(e => e.Empresa).WithMany(emp => emp.Equipos)
            .HasForeignKey(e => e.EmpresaId).OnDelete(DeleteBehavior.Restrict);

        // registrado_por apunta al usuario que lo registró; sin navegación para no acoplar el modelo.
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(e => e.RegistradoPor).OnDelete(DeleteBehavior.Restrict);
    }
}
