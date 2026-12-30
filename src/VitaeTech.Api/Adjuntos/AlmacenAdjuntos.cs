using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Adjuntos;

/// <summary>Un archivo listo para entregar: ya descomprimido y comprobado.</summary>
public sealed record ArchivoParaEntregar(Guid Id, string TipoContenido, byte[] Contenido);

/// <summary>
/// Dónde viven los archivos. Hoy, en PostgreSQL (ver docs/decisiones.md); la interfaz deja moverlos a un almacenamiento
/// externo sin tocar los controladores. Quien lee pasa siempre una consulta que ya pasó por los filtros globales: el
/// aislamiento por empresa no se decide aquí.
/// </summary>
public interface IAlmacenAdjuntos
{
    /// <summary>Agrega el archivo al contexto; se guarda con el SaveChanges de quien llama, en la misma transacción.</summary>
    /// <param name="equipoId">Equipo del archivo.</param>
    /// <param name="empresaId">La del servicio que documenta o, si es la foto, la del equipo.</param>
    /// <param name="archivo">Ya validado.</param>
    /// <param name="autorId">Quién lo sube.</param>
    /// <param name="fecha">Cuándo.</param>
    Adjunto Agregar(Guid equipoId, Guid empresaId, ArchivoNormalizado archivo, Guid autorId, DateTimeOffset fecha);

    /// <summary>El archivo de la consulta (a lo sumo uno), o null si no hay ninguno visible.</summary>
    Task<ArchivoParaEntregar?> LeerAsync(IQueryable<Adjunto> visibles, CancellationToken ct);
}

public sealed class AlmacenAdjuntosPostgres(VitaeDbContext db) : IAlmacenAdjuntos
{
    public Adjunto Agregar(Guid equipoId, Guid empresaId, ArchivoNormalizado archivo, Guid autorId, DateTimeOffset fecha)
    {
        var adjunto = new Adjunto
        {
            EquipoId = equipoId,
            EmpresaId = empresaId,
            TipoContenido = archivo.TipoContenido,
            Codificacion = archivo.Codificacion,
            TamanoOriginal = archivo.Tamano,
            TamanoGuardado = archivo.Contenido.Length,
            Sha256 = SHA256.HashData(archivo.Contenido),
            Contenido = archivo.Contenido,
            CreadoEn = fecha,
            AutorId = autorId,
        };
        db.Adjuntos.Add(adjunto);
        return adjunto;
    }

    public async Task<ArchivoParaEntregar?> LeerAsync(IQueryable<Adjunto> visibles, CancellationToken ct)
    {
        var fila = await visibles.AsNoTracking()
            .Select(a => new { a.Id, a.TipoContenido, a.Codificacion, a.Sha256, a.Contenido })
            .SingleOrDefaultAsync(ct);
        if (fila is null)
        {
            return null;
        }

        if (!SHA256.HashData(fila.Contenido).AsSpan().SequenceEqual(fila.Sha256))
        {
            throw new InvalidDataException($"El adjunto {fila.Id} no coincide con su SHA-256: el archivo guardado se dañó.");
        }

        var contenido = fila.Codificacion == Adjunto.Brotli ? Descomprimir(fila.Contenido) : fila.Contenido;
        return new ArchivoParaEntregar(fila.Id, fila.TipoContenido, contenido);
    }

    private static byte[] Descomprimir(byte[] comprimido)
    {
        using var entrada = new BrotliStream(new MemoryStream(comprimido), CompressionMode.Decompress);
        using var salida = new MemoryStream();
        entrada.CopyTo(salida);
        return salida.ToArray();
    }
}
