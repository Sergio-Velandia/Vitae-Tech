using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos.Configuraciones;

internal sealed class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuario", t =>
            t.HasCheckConstraint("ck_usuario_rol", Restricciones.ValoresPermitidos<Rol>("rol")));
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Nombre).HasMaxLength(200);
        builder.Property(u => u.Correo).HasMaxLength(254);
        builder.HasIndex(u => u.Correo).IsUnique();
        builder.Property(u => u.HashContrasena).HasMaxLength(500);
        builder.Property(u => u.Version).IsRowVersion();
        builder.Ignore(u => u.PuedeIniciarSesion);
    }
}
