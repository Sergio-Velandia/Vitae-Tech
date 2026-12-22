using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos.Configuraciones;

internal sealed class EquipoConfiguracion : IEntityTypeConfiguration<Equipo>
{
    public void Configure(EntityTypeBuilder<Equipo> builder)
    {
        builder.ToTable("equipo", t =>
        {
            t.HasCheckConstraint("ck_equipo_estado", Restricciones.ValoresPermitidos<EstadoEquipo>("estado"));
            t.HasCheckConstraint("ck_equipo_tipo", Restricciones.ValoresPermitidos<TipoEquipo>("tipo"));
            // El cliente puede registrar un equipo sin encontrar su serial: el técnico lo completa antes de activarlo.
            t.HasCheckConstraint("ck_equipo_serial_o_codigo_interno",
                "estado <> 'activo' OR serial IS NOT NULL OR codigo_interno IS NOT NULL");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.CodigoQr).HasMaxLength(100);
        builder.HasIndex(e => e.CodigoQr).IsUnique();
        builder.Property(e => e.Marca).HasMaxLength(100);
        builder.Property(e => e.Modelo).HasMaxLength(100);
        builder.Property(e => e.Serial).HasMaxLength(100);
        builder.Property(e => e.CodigoInterno).HasMaxLength(100);
        builder.HasIndex(e => e.EmpresaId);

        // xmin de PostgreSQL como token de concurrencia: no es una columna nueva.
        builder.Property(e => e.Version).IsRowVersion();

        builder.HasOne(e => e.Empresa).WithMany(emp => emp.Equipos)
            .HasForeignKey(e => e.EmpresaId).OnDelete(DeleteBehavior.Restrict);

        // registrado_por apunta al usuario que lo registró; sin navegación para no acoplar el modelo.
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(e => e.RegistradoPor).OnDelete(DeleteBehavior.Restrict);

        // Ningún registro del equipo se borra (RNF-03): la ficha tampoco se borra en cascada.
        builder.HasOne(e => e.Ficha).WithOne(f => f.Equipo)
            .HasForeignKey<FichaTecnica>(f => f.EquipoId).OnDelete(DeleteBehavior.Restrict);
    }
}
