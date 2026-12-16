using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos.Configuraciones;

internal sealed class MembresiaConfiguracion : IEntityTypeConfiguration<Membresia>
{
    public void Configure(EntityTypeBuilder<Membresia> builder)
    {
        builder.ToTable("membresia");
        builder.HasKey(m => new { m.UsuarioId, m.EmpresaId });
        builder.HasIndex(m => m.EmpresaId);

        builder.HasOne(m => m.Usuario).WithMany(u => u.Membresias)
            .HasForeignKey(m => m.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(m => m.Empresa).WithMany(e => e.Membresias)
            .HasForeignKey(m => m.EmpresaId).OnDelete(DeleteBehavior.Cascade);
    }
}
