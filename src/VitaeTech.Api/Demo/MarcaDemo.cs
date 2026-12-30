using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VitaeTech.Api.Demo;

/// <summary>
/// La marca de que una base es la de la demo. Tiene una sola fila, y PostgreSQL solo deja ponerla en una base sin personas ni empresas
/// y con nombre de demo. Sin ella rechaza vaciar cualquier tabla (migración MarcaDemo): una base real no la puede tener.
/// </summary>
public sealed class MarcaDemo
{
    public const short Unica = 1;

    public short Id { get; set; } = Unica;
    public DateTimeOffset MarcadaEn { get; set; }

    /// <summary>Cuándo volvió por última vez a los datos de ejemplo.</summary>
    public DateTimeOffset? ReiniciadaEn { get; set; }
}

internal sealed class MarcaDemoConfiguracion : IEntityTypeConfiguration<MarcaDemo>
{
    public void Configure(EntityTypeBuilder<MarcaDemo> b)
    {
        b.ToTable("marca_demo", t => t.HasCheckConstraint("ck_marca_demo_unica", "id = 1"));
        b.HasKey(m => m.Id);
        b.Property(m => m.Id).ValueGeneratedNever();
    }
}
