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

        builder.Property(f => f.Procesador).HasMaxLength(LimitesFicha.Corto);
        builder.Property(f => f.SistemaOperativo).HasMaxLength(LimitesFicha.Corto);
        builder.Property(f => f.VersionSo).HasMaxLength(LimitesFicha.Corto);
        builder.Property(f => f.UsoPrincipal).HasMaxLength(LimitesFicha.Corto);
        builder.Property(f => f.AsignadoA).HasMaxLength(LimitesFicha.Corto);
        builder.Property(f => f.PlacaBase).HasMaxLength(LimitesFicha.Corto);
        builder.Property(f => f.Grafica).HasMaxLength(LimitesFicha.Corto);
        builder.Property(f => f.Fuente).HasMaxLength(LimitesFicha.Corto);
        builder.Property(f => f.Red).HasMaxLength(LimitesFicha.Corto);
        builder.Property(f => f.Perifericos).HasMaxLength(LimitesFicha.Largo);
        builder.Property(f => f.SoftwarePrincipal).HasMaxLength(LimitesFicha.Largo);
        builder.Property(f => f.Antivirus).HasMaxLength(LimitesFicha.Corto);
        builder.Property(f => f.Ubicacion).HasMaxLength(LimitesFicha.Corto);
        builder.Property(f => f.HorarioUso).HasMaxLength(LimitesFicha.Corto);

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
