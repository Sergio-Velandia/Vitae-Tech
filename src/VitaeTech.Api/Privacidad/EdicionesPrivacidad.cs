using System.Security.Cryptography;
using System.Text;

namespace VitaeTech.Api.Privacidad;

/// <param name="Numero">1, 2, 3…</param>
/// <param name="PideAceptar">
/// true si es un cambio importante (qué datos, para qué, quién los ve): todos los clientes autorizan de nuevo. false si es solo
/// redacción.
/// </param>
/// <param name="Huella">SHA-256 de los dos textos del código, sin los datos del responsable.</param>
public sealed record Edicion(int Numero, bool PideAceptar, string Huella);

/// <summary>
/// Las ediciones del aviso y la política. Los textos vigentes son <c>Textos/aviso.md</c> y <c>Textos/politica.md</c>.
/// <para>
/// Para cambiarlos: edita los archivos y agrega una edición al final, con su huella y diciendo si el cambio es importante. Sin la
/// edición nueva la API no publica nada y lo dice al arrancar: nadie puede cambiar un texto sin que quede como otra versión.
/// </para>
/// </summary>
public static class EdicionesPrivacidad
{
    public static readonly IReadOnlyList<Edicion> Todas =
    [
        new(1, PideAceptar: true, "f96369c1e09f80948c0c2ef158e4d04d1eb96a6cb54c0b9f9d816d4cb6aa13e2"),
        // Los mismos datos, para lo mismo y vistos por los mismos: más corto, en filas, y dice bien cómo se guarda la contraseña.
        new(2, PideAceptar: false, "0e25fcd1fdfb8ed6d993639882363e49ee751c46b08d46093c8e00b2981af4a5"),
    ];

    public static Edicion Vigente => Todas[^1];

    public static string Aviso { get; } = Leer("aviso");
    public static string Politica { get; } = Leer("politica");

    /// <summary>La misma cuenta que comprueba la base en <c>ck_aviso_publicado_huella</c>.</summary>
    public static string HuellaDe(string aviso, string politica) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{aviso}\n{politica}")));

    private static string Leer(string nombre)
    {
        using var recurso = typeof(EdicionesPrivacidad).Assembly.GetManifestResourceStream($"VitaeTech.Api.Privacidad.{nombre}.md")
            ?? throw new InvalidOperationException($"Falta el texto {nombre}.md entre los recursos de la API.");
        using var lector = new StreamReader(recurso, Encoding.UTF8);
        // Git puede cambiar los finales de línea en Windows: sin esto, la huella dependería del computador.
        return lector.ReadToEnd().ReplaceLineEndings("\n").Trim();
    }
}
