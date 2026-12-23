using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace VitaeTech.Api.Datos;

/// <summary>Página pedida en un listado: <c>?pagina=1&amp;tamano=20</c>.</summary>
public sealed class Paginacion
{
    public const int TamanoMaximo = 100;
    public const int TamanoPorDefecto = 20;

    /// <summary>Número de página, desde 1. Por defecto, 1.</summary>
    [FromQuery(Name = "pagina")]
    [Range(1, 1_000_000, ErrorMessage = "La página empieza en 1.")]
    public int Pagina { get; init; } = 1;

    /// <summary>Elementos por página, de 1 a 100. Por defecto, 20.</summary>
    [FromQuery(Name = "tamano")]
    [Range(1, TamanoMaximo, ErrorMessage = "El tamaño de página va de 1 a 100.")]
    public int Tamano { get; init; } = TamanoPorDefecto;
}

/// <summary>Una página de un listado.</summary>
/// <param name="Elementos">Los elementos de esta página.</param>
/// <param name="Pagina" example="1">Número de página, desde 1.</param>
/// <param name="Tamano" example="20">Elementos por página pedidos.</param>
/// <param name="Total" example="42">Total de elementos del listado completo, con los mismos filtros.</param>
public sealed record ListaPaginada<T>(IReadOnlyList<T> Elementos, int Pagina, int Tamano, int Total);

public static class ExtensionesPaginacion
{
    /// <summary>
    /// Cuenta el total y trae solo la página pedida. La consulta debe venir ordenada de forma estable
    /// (con un desempate único) para que las páginas no repitan ni salten elementos.
    /// </summary>
    public static Task<ListaPaginada<T>> PaginarAsync<T>(this IQueryable<T> consulta, Paginacion paginacion, CancellationToken ct) =>
        consulta.PaginarAsync(filas => filas, paginacion, ct);

    /// <summary>
    /// Igual, pero corta la página antes de aplicar <paramref name="proyectar"/>: lo que cuesta calcular de cada fila (por
    /// ejemplo, el último servicio de un equipo) se calcula solo para las que se devuelven.
    /// </summary>
    public static async Task<ListaPaginada<TDto>> PaginarAsync<T, TDto>(this IQueryable<T> consulta,
        Func<IQueryable<T>, IQueryable<TDto>> proyectar, Paginacion paginacion, CancellationToken ct)
    {
        var total = await consulta.CountAsync(ct);
        var pagina = consulta.Skip((paginacion.Pagina - 1) * paginacion.Tamano).Take(paginacion.Tamano);
        var elementos = await proyectar(pagina).ToListAsync(ct);
        return new ListaPaginada<TDto>(elementos, paginacion.Pagina, paginacion.Tamano, total);
    }
}
