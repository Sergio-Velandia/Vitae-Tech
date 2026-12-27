using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Privacidad;

/// <summary>
/// Publica el aviso y la política con los datos del responsable: guarda una versión nueva si cambió la edición de los textos o los datos
/// de <see cref="OpcionesTecnico"/>. Se hace una sola vez por arranque, antes de la primera petición que lo necesite.
/// </summary>
public sealed class PublicadorAvisos(IServiceScopeFactory ambitos, IOptions<OpcionesTecnico> tecnico, TimeProvider reloj, ILogger<PublicadorAvisos> log)
    : IDisposable
{
    private readonly SemaphoreSlim _turno = new(1, 1);
    private volatile bool _listo;

    public async Task AsegurarAsync(CancellationToken ct)
    {
        if (_listo)
        {
            return;
        }

        await _turno.WaitAsync(ct);
        try
        {
            if (!_listo)
            {
                await PublicarAsync(ct);
                _listo = true;
            }
        }
        finally
        {
            _turno.Release();
        }
    }

    private async Task PublicarAsync(CancellationToken ct)
    {
        await using var ambito = ambitos.CreateAsyncScope();
        var db = ambito.ServiceProvider.GetRequiredService<VitaeDbContext>();
        var anterior = await db.AvisosPublicados.AsNoTracking().OrderByDescending(a => a.Version).FirstOrDefaultAsync(ct);
        if (Siguiente(anterior, EdicionesPrivacidad.Todas, EdicionesPrivacidad.Aviso, EdicionesPrivacidad.Politica, tecnico.Value, reloj.GetUtcNow())
            is not { } nuevo)
        {
            return;
        }

        db.AvisosPublicados.Add(nuevo);
        try
        {
            await db.SaveChangesAsync(ct);
            log.LogInformation("Aviso de privacidad publicado: versión {Version}, edición {Edicion}, pide aceptar: {PideAceptar}",
                nuevo.Version, nuevo.Edicion, nuevo.PideAceptar);
        }
        catch (DbUpdateException ex) when (ex.EsViolacionUnica())
        {
            // Otra instancia de la API publicó la misma versión en este momento.
        }
    }

    /// <summary>La versión que hay que publicar después de <paramref name="anterior"/>, o null si sigue al día.</summary>
    internal static AvisoPublicado? Siguiente(AvisoPublicado? anterior, IReadOnlyList<Edicion> ediciones, string aviso, string politica,
        OpcionesTecnico tecnico, DateTimeOffset ahora)
    {
        var vigente = ediciones[^1];
        if (EdicionesPrivacidad.HuellaDe(aviso, politica) != vigente.Huella)
        {
            throw new InvalidOperationException(
                $"El aviso o la política de privacidad cambiaron y siguen como edición {vigente.Numero}. Agrega una edición nueva en "
                + $"EdicionesPrivacidad.cs con la huella {EdicionesPrivacidad.HuellaDe(aviso, politica)} y di si el cambio es importante.");
        }

        // Una API más vieja que la base no despublica lo nuevo.
        if (anterior is not null && anterior.Edicion > vigente.Numero)
        {
            return null;
        }

        var avisoFinal = ConResponsable(aviso, tecnico);
        var politicaFinal = ConResponsable(politica, tecnico);
        var huella = EdicionesPrivacidad.HuellaDe(avisoFinal, politicaFinal);
        if (anterior?.Huella == huella)
        {
            return null;
        }

        var responsable = Responsable(tecnico);
        return new AvisoPublicado
        {
            Version = (anterior?.Version ?? 0) + 1,
            Edicion = vigente.Numero,
            Aviso = avisoFinal,
            Politica = politicaFinal,
            Responsable = responsable,
            Huella = huella,
            PublicadoEn = ahora,
            PideAceptar = anterior is null
                || anterior.Responsable != responsable
                || ediciones.Any(e => e.Numero > anterior.Edicion && e.PideAceptar),
        };
    }

    private static string Responsable(OpcionesTecnico t) =>
        string.IsNullOrWhiteSpace(t.Nit) ? t.NombreComercial.Trim() : $"{t.NombreComercial.Trim()}, NIT {t.Nit.Trim()}";

    private static string ConResponsable(string texto, OpcionesTecnico t)
    {
        static string OPendiente(string? valor) => string.IsNullOrWhiteSpace(valor) ? "pendiente de completar" : valor.Trim();
        var ficha = $"""
            - Nombre: {Responsable(t)}
            - Domicilio: {OPendiente(t.Domicilio)}
            - Dirección: {OPendiente(t.Direccion)}
            - Correo: {t.Correo.Trim()}
            - Teléfono: {t.Telefono.Trim()}
            """.ReplaceLineEndings("\n");
        return texto
            .Replace("{responsable}", ficha, StringComparison.Ordinal)
            .Replace("{nombre}", t.NombreComercial.Trim(), StringComparison.Ordinal)
            .Replace("{correo}", t.Correo.Trim(), StringComparison.Ordinal)
            .Replace("{telefono}", t.Telefono.Trim(), StringComparison.Ordinal);
    }

    public void Dispose() => _turno.Dispose();
}
