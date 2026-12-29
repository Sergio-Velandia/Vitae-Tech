using System.ComponentModel.DataAnnotations;
using Npgsql;

namespace VitaeTech.Api.Demo;

/// <summary>Los límites de la demo (sección "Demo"). Solo se leen con el modo demo activado.</summary>
public sealed class OpcionesDemo
{
    public const string Seccion = "Demo";

    /// <summary>Cada cuánto vuelve a los datos de ejemplo.</summary>
    [Range(2, 1440)]
    public int MinutosEntreReinicios { get; set; } = 120;

    /// <summary>Peticiones de una misma IP por minuto, de cualquier tipo.</summary>
    [Range(1, 100_000)]
    public int PeticionesPorMinuto { get; set; } = 240;

    /// <summary>Registros que admite entre un reinicio y otro, sumando a todos los visitantes.</summary>
    [Range(1, 100_000)]
    public int RegistrosPorReinicio { get; set; } = 300;

    /// <summary>Registros de una misma IP entre un reinicio y otro: un visitante no agota el cupo de los demás.</summary>
    [Range(1, 100_000)]
    public int RegistrosPorVisitante { get; set; } = 40;
}

/// <summary>
/// La demo pública (RF-22): deja entrar sin contraseña y borra todo cada cierto tiempo, así que nunca puede activarse por descuido.
/// Viene apagada, solo la enciende <c>Demo:Habilitada=true</c>, y si la configuración deja alguna duda la API no arranca: ni en
/// modo normal ni en modo demo. Usa su propia base, con su propia cadena (<c>ConnectionStrings:Demo</c>).
/// </summary>
public static class ModoDemo
{
    public const string Cadena = "Demo";

    /// <summary>Cómo termina el nombre de la base de la demo. La marca de la base lo exige también (migración MarcaDemo).</summary>
    public const string Sufijo = "_demo";

    private const string Interruptor = $"{OpcionesDemo.Seccion}:Habilitada";

    /// <summary>Si la configuración pide el modo demo. Falla si no está claro.</summary>
    public static bool Leer(IConfiguration config, IHostEnvironment entorno)
    {
        var valor = config[Interruptor];
        var habilitada = false;
        if (valor is not null && !bool.TryParse(valor, out habilitada))
        {
            throw Duda($"{Interruptor} vale \"{valor}\". Solo admite true o false.");
        }

        var cadenaDemo = config.GetConnectionString(Cadena);
        if (!habilitada)
        {
            if (!string.IsNullOrWhiteSpace(cadenaDemo) || entorno.IsEnvironment("Demo")
                || config.GetSection(OpcionesDemo.Seccion).GetChildren().Any(c => !c.Key.Equals("Habilitada", StringComparison.OrdinalIgnoreCase)))
            {
                throw Duda($"Hay configuración de la demo, pero {Interruptor} no es true. Actívala o quita ConnectionStrings:{Cadena}, "
                    + "las demás opciones de Demo y el entorno \"Demo\".");
            }

            return false;
        }

        if (!string.IsNullOrWhiteSpace(config.GetConnectionString("Postgres")))
        {
            throw Duda("Están a la vez el modo demo y ConnectionStrings:Postgres, la base real. La demo borra sus datos: quita una de las dos.");
        }

        if (entorno.IsDevelopment() || config.GetValue("BaseDatos:SembrarDatosDesarrollo", false))
        {
            throw Duda("El modo demo no se combina con el entorno Development ni con BaseDatos:SembrarDatosDesarrollo. Usa ASPNETCORE_ENVIRONMENT=Demo.");
        }

        if (string.IsNullOrWhiteSpace(cadenaDemo))
        {
            throw Duda($"Falta ConnectionStrings:{Cadena}, la base propia de la demo.");
        }

        if (new NpgsqlConnectionStringBuilder(cadenaDemo).Database is not { } nombre || !nombre.EndsWith(Sufijo, StringComparison.Ordinal))
        {
            throw Duda($"La base de ConnectionStrings:{Cadena} debe tener un nombre que termine en \"{Sufijo}\".");
        }

        return true;
    }

    /// <summary>Lo que ya comprobó <see cref="Leer"/> al arrancar.</summary>
    public static bool Activo(IConfiguration config) => bool.TryParse(config[Interruptor], out var habilitada) && habilitada;

    private static InvalidOperationException Duda(string detalle) => new($"No se sabe si esto es la demo, y la API no arranca. {detalle}");
}
