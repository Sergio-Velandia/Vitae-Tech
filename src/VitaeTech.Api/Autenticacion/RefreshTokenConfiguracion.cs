using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Autenticacion;

internal sealed class RefreshTokenConfiguracion : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_token");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.HashToken).HasMaxLength(64);
        builder.HasIndex(r => r.HashToken).IsUnique();
        builder.HasIndex(r => r.UsuarioId);
        builder.Property(r => r.MotivoRevocacion).HasMaxLength(100);
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(r => r.UsuarioId).OnDelete(DeleteBehavior.Cascade);
    }
}
