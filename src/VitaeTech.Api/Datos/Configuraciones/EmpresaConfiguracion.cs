using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos.Configuraciones;

internal sealed class EmpresaConfiguracion : IEntityTypeConfiguration<Empresa>
{
    public void Configure(EntityTypeBuilder<Empresa> builder)
    {
        builder.ToTable("empresa", t =>
            t.HasCheckConstraint("ck_empresa_tipo", Restricciones.ValoresPermitidos<TipoEmpresa>("tipo")));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Nombre).HasMaxLength(200);
        builder.Property(e => e.Contacto).HasMaxLength(200);
        builder.Property(e => e.Version).IsRowVersion();
    }
}
