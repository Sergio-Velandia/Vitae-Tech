using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Privacidad;

/// <summary>Quién falta por autorizar el tratamiento de sus datos, y la constancia de cada autorización.</summary>
public sealed class ServicioAutorizaciones(VitaeDbContext db, PublicadorAvisos publicador, TimeProvider reloj)
{
    /// <summary>La versión publicada más reciente: la que se muestra y se autoriza.</summary>
    public async Task<AvisoPublicado> VigenteAsync(CancellationToken ct)
    {
        await publicador.AsegurarAsync(ct);
        return await db.AvisosPublicados.AsNoTracking().OrderByDescending(a => a.Version).FirstAsync(ct);
    }

    /// <summary>
    /// Desde qué versión sirve una autorización: la última que pidió aceptar. Las que solo corrigen redacción no la mueven.
    /// </summary>
    public async Task<int> MinimaAceptableAsync(CancellationToken ct)
    {
        await publicador.AsegurarAsync(ct);
        return await db.AvisosPublicados.Where(a => a.PideAceptar).MaxAsync(a => a.Version, ct);
    }

    /// <summary>
    /// true si a esa persona le falta autorizar. Solo se exige a los clientes: el técnico es el responsable del tratamiento. Lo que el
    /// técnico declaró al crear la cuenta no cuenta: tiene que autorizar la persona.
    /// </summary>
    public async Task<bool> PendienteAsync(Guid usuarioId, Rol rol, CancellationToken ct)
    {
        if (rol != Rol.Cliente)
        {
            return false;
        }

        // Una sola consulta, porque pasa en cada petición de un cliente. Sin ningún aviso publicado, nadie está al día.
        await publicador.AsegurarAsync(ct);
        return !await db.Autorizaciones.AnyAsync(a => a.UsuarioId == usuarioId && a.Medio != MedioAutorizacion.DeclaradaPorTecnico
            && a.VersionAviso >= db.AvisosPublicados.Where(p => p.PideAceptar).Max(p => p.Version), ct);
    }

    /// <summary>Si esa versión existe y su autorización alcanza para entrar.</summary>
    public async Task<bool> SirveAsync(int version, CancellationToken ct) =>
        version >= await MinimaAceptableAsync(ct) && await db.AvisosPublicados.AnyAsync(a => a.Version == version, ct);

    /// <summary>Guarda la constancia. Repetirla no cambia nada, y conserva la fecha de la primera.</summary>
    public async Task RegistrarAsync(Guid usuarioId, int version, MedioAutorizacion medio, CancellationToken ct)
    {
        var id = Guid.CreateVersion7();
        var fecha = reloj.GetUtcNow();
        var valor = ConvertidorEnumSnakeCase<MedioAutorizacion>.ATexto(medio);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO autorizacion (id, usuario_id, version_aviso, fecha, medio) VALUES ({id}, {usuarioId}, {version}, {fecha}, {valor})
            ON CONFLICT (usuario_id, version_aviso, medio) DO NOTHING
            """, ct);
    }
}
