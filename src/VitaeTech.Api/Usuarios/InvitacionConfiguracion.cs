using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Usuarios;

internal sealed class InvitacionConfiguracion : IEntityTypeConfiguration<Invitacion>
{
    public void Configure(EntityTypeBuilder<Invitacion> builder)
    {
        builder.ToTable("invitacion", t =>
            t.HasCheckConstraint("ck_invitacion_vencimiento", "expira_en > creada_en"));
        builder.HasKey(i => i.Id);
        builder.Property(i => i.HashToken).HasMaxLength(64);
        builder.HasIndex(i => i.HashToken).IsUnique();
        builder.HasIndex(i => i.UsuarioId);

        // Los usuarios no se borran; Restrict deja constancia de que una invitación no se pierde en cascada.
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(i => i.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany()
            .HasForeignKey(i => i.CreadaPor).OnDelete(DeleteBehavior.Restrict);
    }
}
