using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VitaeTech.Api.Usuarios;

/// <summary>
/// Qué contraseñas no sirven y por qué. Pide largo, no símbolos: obligar a poner uno termina en "Password1!". Rechaza lo que alguien
/// probaría primero. Se revisa solo al definir una contraseña, nunca al iniciar sesión.
/// <para>
/// La misma regla está en <c>web/src/contrasenas/politica.ts</c>, para avisar mientras se escribe. Las dos se prueban con
/// <c>tests/casos-contrasena.json</c>. La lista de comunes es propia y corta: no es una base de contraseñas filtradas.
/// </para>
/// </summary>
public static partial class PoliticaContrasena
{
    public const int Minimo = 12;
    public const int Maximo = 200;

    internal const string Corta = "La contraseña debe tener al menos 12 caracteres.";
    internal const string Nombre = "Lleva tu nombre. Es de lo primero que alguien probaría: usa otras palabras.";
    internal const string Correo = "Lleva una parte de tu correo. Es de lo primero que alguien probaría: usa otras palabras.";
    internal const string Aplicacion = "Lleva el nombre de esta aplicación. Es de lo primero que alguien probaría aquí: usa otras palabras.";
    internal const string Repetida = "Repite lo mismo varias veces, y eso se adivina rápido. Usa palabras distintas.";
    internal const string Secuencia = "Lleva una secuencia, como 1234, abcd o qwerty. Se prueban primero: quítala.";
    internal const string Comun = "Solo junta palabras o claves muy usadas, y esas se prueban primero. Agrega palabras menos comunes.";

    private static readonly string[] _teclado = ["qwertyuiop", "asdfghjkl", "zxcvbnm"];

    /// <summary>De la más larga a la más corta: "administrador" se quita entera, no solo "admin".</summary>
    private static readonly Lazy<string[]> _comunes = new(() =>
    {
        using var recurso = typeof(PoliticaContrasena).Assembly.GetManifestResourceStream("VitaeTech.Api.Usuarios.contrasenas-comunes.txt")
            ?? throw new InvalidOperationException("Falta la lista de contraseñas comunes entre los recursos de la API.");
        using var lector = new StreamReader(recurso, Encoding.UTF8);
        return [.. lector.ReadToEnd().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).OrderByDescending(p => p.Length)];
    });

    /// <summary>Por qué no sirve, en una frase para quien la escribió, o null si sirve. El mensaje nunca la repite.</summary>
    public static string? Revisar(string contrasena, string nombre, string correo)
    {
        if (contrasena.Length < Minimo)
        {
            return Corta;
        }

        var simple = Normalizar(contrasena);
        // "C0ntr4sen4" es "contrasena" para quien la quiera adivinar.
        var sinDisfraz = SinDisfraz(simple);
        bool Lleva(string dato) => simple.Contains(dato, StringComparison.Ordinal) || sinDisfraz.Contains(dato, StringComparison.Ordinal);

        var palabras = Trozos(simple);
        // Un nombre de tres letras, como Ana, está dentro de muchas palabras: solo cuenta si va suelto.
        if (Trozos(Normalizar(nombre)).Any(n => n.Length >= 4 ? Lleva(n) : n.Length == 3 && palabras.Contains(n)))
        {
            return Nombre;
        }

        var arroba = correo.LastIndexOf('@');
        var usuario = Normalizar(arroba < 0 ? correo : correo[..arroba]);
        // Del dominio, todo menos el final (.com, .co).
        var dominio = arroba < 0 ? [] : Normalizar(correo[(arroba + 1)..]).Split('.')[..^1];
        if (Trozos(usuario).Append(usuario).Concat(dominio).Any(c => c.Length >= 4 && Lleva(c)))
        {
            return Correo;
        }

        if (Lleva("vitae"))
        {
            return Aplicacion;
        }

        if (UnTrozoRepetido().IsMatch(simple) || simple.Distinct().Count() < 5)
        {
            return Repetida;
        }

        if (TieneSecuencia(simple))
        {
            return Secuencia;
        }

        return SoloComunes(simple) || SoloComunes(sinDisfraz) ? Comun : null;
    }

    /// <summary>En minúsculas y sin tildes.</summary>
    private static string Normalizar(string texto) =>
        string.Concat(texto.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
            .ToLowerInvariant();

    private static string SinDisfraz(string texto) => string.Concat(texto.Select(c => c switch
    {
        '0' => 'o',
        '1' or '!' => 'i',
        '3' => 'e',
        '4' or '@' => 'a',
        '5' or '$' => 's',
        '7' => 't',
        _ => c,
    }));

    private static string[] Trozos(string texto) => NoEsLetraNiNumero().Split(texto).Where(t => t.Length > 0).ToArray();

    /// <summary>Cuatro seguidas del abecedario, de los números o iguales; o cinco de una fila del teclado. En los dos sentidos.</summary>
    private static bool TieneSecuencia(string texto)
    {
        for (var i = 0; i + 4 <= texto.Length; i++)
        {
            var trozo = texto.Substring(i, 4);
            var paso = trozo[1] - trozo[0];
            if (paso is >= -1 and <= 1 && trozo.All(char.IsAsciiLetterOrDigit) && trozo[2] - trozo[1] == paso && trozo[3] - trozo[2] == paso)
            {
                return true;
            }
        }

        return _teclado.Any(fila => Enumerable.Range(0, fila.Length - 4).Any(i =>
        {
            var tramo = fila.Substring(i, 5);
            return texto.Contains(tramo, StringComparison.Ordinal) || texto.Contains(new string([.. tramo.Reverse()]), StringComparison.Ordinal);
        }));
    }

    /// <summary>Si al quitar las palabras comunes casi no quedan letras. Los números no cuentan: un año al final no la mejora.</summary>
    private static bool SoloComunes(string texto)
    {
        var resto = texto;
        foreach (var palabra in _comunes.Value)
        {
            resto = resto.Replace(palabra, " ", StringComparison.Ordinal);
        }

        return resto != texto && resto.Count(char.IsAsciiLetterLower) < 5;
    }

    [GeneratedRegex(@"^(.+?)\1+$", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex UnTrozoRepetido();

    [GeneratedRegex("[^a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NoEsLetraNiNumero();
}
