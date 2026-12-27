using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos.Configuraciones;

internal sealed class FichaTecnicaConfiguracion : IEntityTypeConfiguration<FichaTecnica>
{
    public void Configure(EntityTypeBuilder<FichaTecnica> builder)
    {
        builder.ToTable("ficha_tecnica", t =>
        {
            t.HasCheckConstraint("ck_ficha_tecnica_almacenamiento_tipo", Restricciones.ValoresPermitidos<TipoAlmacenamiento>("almacenamiento_tipo"));
            t.HasCheckConstraint("ck_ficha_tecnica_estado_fisico",
                "estado_fisico IS NULL OR " + Restricciones.ValoresPermitidos<EstadoFisico>("estado_fisico"));
            t.HasCheckConstraint("ck_ficha_tecnica_ram_gb", "ram_gb > 0");
            t.HasCheckConstraint("ck_ficha_tecnica_almacenamiento_gb", "almacenamiento_gb > 0");
        });
        builder.HasKey(f => f.EquipoId);


        builder.HasOne<Adjunto>().WithMany()
            .HasForeignKey(f => f.FotoAdjuntoId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Largo máximo de los textos de la ficha (los mismos límites valida la API).</summary>
public static class LimitesFicha
{
    public const int Corto = 200;
    public const int Largo = 500;
}
