using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Privacidad;

/// <summary>
/// Publica el aviso y la política con los datos del responsable: guarda una versión nueva si cambió la edición de los textos o los datos
/// de <see cref="OpcionesTecnico"/>. Se hace una sola vez por arranque, antes de la primera petición que lo necesite.
/// </summary>
public sealed partial class PublicadorAvisos(IServiceScopeFactory ambitos, IOptions<OpcionesTecnico> tecnico, TimeProvider reloj, ILogger<PublicadorAvisos> log)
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

    /// <summary>Quién es, completo. Se guarda para saber si cambió el responsable, no se publica: mostrar u ocultar el NIT no obliga a nadie a autorizar de nuevo.</summary>
    private static string Responsable(OpcionesTecnico t) =>
        string.IsNullOrWhiteSpace(t.Nit) ? t.NombreComercial.Trim() : $"{t.NombreComercial.Trim()}, NIT {t.Nit.Trim()}";

    private static string ConResponsable(string texto, OpcionesTecnico t)
    {
        var ficha = new (bool Mostrar, string Nombre, string? Valor)[]
        {
            (true, "Nombre", t.NombreComercial),
            (t.MostrarNit, "NIT", t.Nit),
            (t.MostrarDomicilio, "Domicilio", t.Domicilio),
            (t.MostrarDireccion, "Dirección", t.Direccion),
            (true, "Correo", t.Correo),
            (t.MostrarTelefono, "Teléfono", t.Telefono),
        };
        return (t.MostrarTelefono ? texto : texto.Replace(" o llama al {telefono}", string.Empty, StringComparison.Ordinal))
            .Replace("{responsable}", string.Join('\n', ficha.Where(d => d.Mostrar).Select(d => $"| {d.Nombre} | {d.Valor!.Trim()} |")), StringComparison.Ordinal)
            .Replace("{nombre}", t.NombreComercial.Trim(), StringComparison.Ordinal)
            .Replace("{correo}", t.Correo.Trim(), StringComparison.Ordinal)
            .Replace("{telefono}", t.Telefono.Trim(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Un texto ya publicado, sin los datos del responsable que hoy no se muestran. Una versión anterior los dice, y no se puede cambiar: se
    /// quitan al entregarla, y el texto lo avisa.
    /// </summary>
    internal static string ParaMostrar(string texto, OpcionesTecnico t)
    {
        var visible = texto;
        foreach (var (mostrar, dato) in new[]
        {
            (t.MostrarNit, NitPublicado()),
            (t.MostrarTelefono, TelefonoPublicado()),
            (t.MostrarDomicilio, DomicilioPublicado()),
            (t.MostrarDireccion, DireccionPublicada()),
        })
        {
            visible = mostrar ? visible : dato.Replace(visible, string.Empty);
        }

        return visible == texto ? texto : $"> De esta versión no se muestran algunos datos de contacto del responsable. El texto completo se conserva.\n\n{visible}";
    }

    // Los datos salen en la ficha del responsable, como lista en la primera edición y en filas desde la segunda, y el teléfono también en una frase.
    [GeneratedRegex(@"(?<=^- Nombre: .*), NIT [0-9A-Za-z.\-]+$|^\| NIT \|.*\n", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex NitPublicado();

    [GeneratedRegex(@"\n- Teléfono: .*$|^\| Teléfono \|.*\n| o llama al \+?[0-9 ()\-]+", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex TelefonoPublicado();

    [GeneratedRegex(@"^(- Domicilio: |\| Domicilio \|).*\n", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex DomicilioPublicado();

    [GeneratedRegex(@"^(- Dirección: |\| Dirección \|).*\n", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex DireccionPublicada();

    public void Dispose() => _turno.Dispose();
}
