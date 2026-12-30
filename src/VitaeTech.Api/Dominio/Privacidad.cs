namespace VitaeTech.Api.Dominio;

/// <summary>
/// Un aviso de privacidad con su política, tal como se publicaron. No cambia nunca (trigger): si el texto cambia, se publica otra
/// versión. Así se sabe qué leyó exactamente quien lo autorizó.
/// </summary>
public class AvisoPublicado
{
    /// <summary>Llave: 1, 2, 3… en el orden en que se publicaron.</summary>
    public int Version { get; set; }

    /// <summary>La edición de los textos del código de la que salió (<c>EdicionesPrivacidad</c>).</summary>
    public int Edicion { get; set; }

    /// <summary>El aviso corto, el que se lee antes de autorizar.</summary>
    public required string Aviso { get; set; }

    /// <summary>La política de tratamiento completa.</summary>
    public required string Politica { get; set; }

    /// <summary>Nombre y NIT del responsable. Si cambian, hay que autorizar de nuevo: se autorizó a otra persona.</summary>
    public required string Responsable { get; set; }

    /// <summary>SHA-256 de los dos textos, en hexadecimal. La base comprueba que coincida.</summary>
    public required string Huella { get; set; }

    public DateTimeOffset PublicadoEn { get; set; }

    /// <summary>Si obliga a autorizar de nuevo a quien ya había autorizado una versión anterior.</summary>
    public bool PideAceptar { get; set; }
}

// "invitacion" | "al_entrar" | "declarada_por_tecnico".
public enum MedioAutorizacion
{
    /// <summary>La persona marcó la casilla al crear su contraseña con el enlace.</summary>
    Invitacion,

    /// <summary>La persona marcó la casilla al iniciar sesión.</summary>
    AlEntrar,

    /// <summary>
    /// El técnico declaró, al crear la cuenta, que la persona le autorizó usar su nombre y su correo. No reemplaza a la de la
    /// persona: con esta sola no se entra.
    /// </summary>
    DeclaradaPorTecnico,
}

/// <summary>Constancia de una autorización (Ley 1581, art. 12). Tampoco cambia ni se borra. No guarda la IP: no hace falta.</summary>
public class Autorizacion
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; set; }
    public int VersionAviso { get; set; }
    public DateTimeOffset Fecha { get; set; }
    public MedioAutorizacion Medio { get; set; }
}
