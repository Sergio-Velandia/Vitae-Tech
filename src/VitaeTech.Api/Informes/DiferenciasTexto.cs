using System.Text.RegularExpressions;

namespace VitaeTech.Api.Informes;

/// <summary>Qué le pasó a un pedazo de texto en una corrección.</summary>
internal enum Marca
{
    Igual,
    Quitado,
    Agregado,
}

/// <summary>
/// Qué cambió entre dos textos, palabra por palabra, para resaltarlo en las correcciones. Es la misma comparación de la
/// app (<c>web/src/utilidades/diferencias.ts</c>): la subsecuencia común más larga entre las palabras, con los mismos
/// límites, para que el PDF y la pantalla marquen lo mismo.
/// </summary>
internal static partial class DiferenciasTexto
{
    /// <summary>Más allá de esto (palabras × palabras) no se compara: van los dos textos completos.</summary>
    private const int CeldasMaximas = 1_000_000;

    /// <summary>Si se conserva menos de esta parte de las palabras, resaltar confunde más de lo que ayuda.</summary>
    private const double ParteMinimaIgual = 0.3;

    /// <summary>
    /// Las palabras de cada texto con su marca (con los espacios que las siguen), o null si no vale la pena resaltar:
    /// textos iguales, demasiado largos o que cambiaron casi por completo.
    /// </summary>
    public static (List<(string Texto, Marca Marca)> Antes, List<(string Texto, Marca Marca)> Ahora)? Comparar(string antes, string ahora)
    {
        var a = Palabras(antes);
        var b = Palabras(ahora);
        if (antes == ahora || a.Length == 0 || b.Length == 0 || (long)a.Length * b.Length > CeldasMaximas)
        {
            return null;
        }

        // largo[i, j]: la subsecuencia común más larga entre a[i..] y b[j..].
        var largo = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                largo[i, j] = Iguales(a[i], b[j]) ? largo[i + 1, j + 1] + 1 : Math.Max(largo[i + 1, j], largo[i, j + 1]);
            }
        }

        if ((double)largo[0, 0] / Math.Max(a.Length, b.Length) < ParteMinimaIgual)
        {
            return null;
        }

        var tramosAntes = new List<(string, Marca)>();
        var tramosAhora = new List<(string, Marca)>();
        int x = 0, y = 0;
        while (x < a.Length || y < b.Length)
        {
            if (x < a.Length && y < b.Length && Iguales(a[x], b[y]))
            {
                tramosAntes.Add((a[x++], Marca.Igual));
                tramosAhora.Add((b[y++], Marca.Igual));
            }
            else if (y == b.Length || (x < a.Length && largo[x + 1, y] >= largo[x, y + 1]))
            {
                tramosAntes.Add((a[x++], Marca.Quitado));
            }
            else
            {
                tramosAhora.Add((b[y++], Marca.Agregado));
            }
        }

        return (tramosAntes, tramosAhora);
    }

    public static string[] Palabras(string texto) => [.. Palabra().Matches(texto).Select(m => m.Value)];

    private static bool Iguales(string a, string b) => a.AsSpan().Trim().SequenceEqual(b.AsSpan().Trim());

    [GeneratedRegex(@"\s*\S+\s*", RegexOptions.CultureInvariant)]
    private static partial Regex Palabra();
}
