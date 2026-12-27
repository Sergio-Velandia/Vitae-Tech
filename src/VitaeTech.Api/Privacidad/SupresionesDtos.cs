using System.ComponentModel.DataAnnotations;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Privacidad;

/// <summary>Una solicitud de borrado de datos personales.</summary>
/// <param name="Id">Identificador.</param>
/// <param name="UsuarioId">La cuenta de la persona, si tiene una.</param>
/// <param name="UsuarioNombre" example="Persona eliminada">Nombre actual de esa cuenta.</param>
/// <param name="CuentaBorrada" example="true">Si ya se borraron los datos de la cuenta.</param>
/// <param name="SolicitadaEn" example="2026-12-28">Día en que llegó.</param>
/// <param name="Limite" example="2027-01-18">Último día para atenderla: 15 días hábiles, sin descontar festivos.</param>
/// <param name="Motivo" example="Lo pidió por correo.">Por qué se borra.</param>
/// <param name="RegistradaEn">Cuándo se anotó en Vitae Tech.</param>
/// <param name="AtendidaEn">Cuándo se cerró; null si sigue abierta.</param>
/// <param name="Borrados" example="4">Cuántas cosas se borraron con ella.</param>
public sealed record SupresionDto(
    Guid Id, Guid? UsuarioId, string? UsuarioNombre, bool CuentaBorrada, DateOnly SolicitadaEn, DateOnly Limite, string Motivo,
    DateTimeOffset RegistradaEn, DateTimeOffset? AtendidaEn, int Borrados);

/// <summary>Una solicitud con su constancia.</summary>
/// <param name="Solicitud">La solicitud.</param>
/// <param name="Constancia">Qué se borró, de lo más antiguo a lo más reciente.</param>
public sealed record SupresionDetalleDto(SupresionDto Solicitud, IReadOnlyList<ConstanciaDto> Constancia);

/// <summary>Constancia de una cosa borrada. Dice dónde y quién, nunca qué.</summary>
/// <param name="Fecha">Cuándo.</param>
/// <param name="AutorNombre" example="Técnico Vitae">Quién lo borró.</param>
/// <param name="Lugar" example="Diagnóstico">Dónde estaba.</param>
/// <param name="RegistroId">El registro, para encontrarlo en la base.</param>
public sealed record ConstanciaDto(DateTimeOffset Fecha, string AutorNombre, string Lugar, Guid RegistroId);

/// <summary>Una solicitud nueva.</summary>
/// <param name="SolicitadaEn" example="2026-12-28">Día en que llegó. No puede ser futuro.</param>
/// <param name="Motivo" example="Lo pidió por correo.">Por qué se borra. No escribas el dato ni el nombre de la persona.</param>
/// <param name="UsuarioId">La cuenta de la persona, si tiene una.</param>
public sealed record NuevaSupresion(
    [Required(ErrorMessage = "Escribe qué día llegó la solicitud.")] DateOnly? SolicitadaEn,
    [Required(ErrorMessage = "Escribe el motivo."), StringLength(500, MinimumLength = 5, ErrorMessage = "El motivo debe tener entre 5 y 500 caracteres."), SinSecretos]
    string Motivo,
    Guid? UsuarioId = null)
{
    /// <summary>Sin el contenido: ASP.NET escribe los argumentos de cada acción en su registro detallado.</summary>
    public override string ToString() => nameof(NuevaSupresion);
}

/// <summary>Otro motivo para una solicitud abierta.</summary>
/// <param name="Motivo" example="Lo pidió por teléfono.">No escribas el dato ni el nombre de la persona.</param>
public sealed record CambiarMotivo(
    [Required(ErrorMessage = "Escribe el motivo."), StringLength(500, MinimumLength = 5, ErrorMessage = "El motivo debe tener entre 5 y 500 caracteres."), SinSecretos]
    string Motivo)
{
    /// <summary>Sin el contenido: ASP.NET escribe los argumentos de cada acción en su registro detallado.</summary>
    public override string ToString() => nameof(CambiarMotivo);
}

/// <summary>Lo que se busca. Va en el cuerpo y no en la dirección, para que no quede en ningún registro.</summary>
/// <param name="Fragmento" example="Persona Ficticia">Un nombre, un correo, un teléfono. Al menos 3 caracteres; se buscan palabras completas.</param>
public sealed record BuscarDatos([Required(ErrorMessage = "Escribe lo que quieres buscar."), StringLength(200, MinimumLength = 3, ErrorMessage = "Escribe entre 3 y 200 caracteres.")] string Fragmento)
{
    /// <summary>Sin el contenido: ASP.NET escribe los argumentos de cada acción en su registro detallado.</summary>
    public override string ToString() => nameof(BuscarDatos);
}

/// <summary>Dónde aparece un dato.</summary>
/// <param name="Coincidencias">Los textos donde está, hasta 200.</param>
/// <param name="HayMas" example="false">Si quedaron coincidencias sin mostrar.</param>
/// <param name="Cuentas">Las cuentas de clientes con ese nombre o ese correo.</param>
public sealed record ResultadoBusqueda(IReadOnlyList<CoincidenciaDto> Coincidencias, bool HayMas, IReadOnlyList<CuentaCoincidenteDto> Cuentas);

/// <summary>Un texto que contiene el dato.</summary>
/// <param name="Tabla" example="etapa_servicio">Con el registro y el campo, lo que se envía para tacharlo.</param>
/// <param name="RegistroId">Registro.</param>
/// <param name="Campo" example="diagnostico">Campo.</param>
/// <param name="Lugar" example="Diagnóstico">Nombre del campo.</param>
/// <param name="Antes">Cómo está.</param>
/// <param name="Despues">Cómo quedaría.</param>
/// <param name="EquipoCodigo" example="VT-7K3M9QPA">Equipo, si es de uno.</param>
/// <param name="Equipo" example="Marca Modelo">Marca y modelo.</param>
/// <param name="TipoEvento" example="servicio">El evento al que pertenece, si es del historial.</param>
/// <param name="Fecha">Fecha de ese evento.</param>
/// <param name="Empresa">La empresa que tenía el equipo entonces.</param>
public sealed record CoincidenciaDto(
    string Tabla, Guid RegistroId, string Campo, string Lugar, string Antes, string Despues, string? EquipoCodigo, string? Equipo, string? TipoEvento,
    DateTimeOffset? Fecha, string? Empresa);

/// <summary>Una cuenta que coincide con lo buscado.</summary>
/// <param name="Id">Usuario.</param>
/// <param name="Nombre">Nombre.</param>
/// <param name="Correo">Correo.</param>
public sealed record CuentaCoincidenteDto(Guid Id, string Nombre, string Correo);

/// <summary>Un registro elegido de la búsqueda.</summary>
/// <param name="Tabla" example="etapa_servicio">Tabla.</param>
/// <param name="RegistroId">Registro.</param>
/// <param name="Campo" example="diagnostico">Campo.</param>
public sealed record RegistroElegido([Required] string Tabla, Guid RegistroId, [Required] string Campo);

/// <summary>Los registros donde se tacha un dato.</summary>
/// <param name="Fragmento">El mismo que se buscó.</param>
/// <param name="Registros">Los elegidos, uno por uno.</param>
/// <param name="Confirmo" example="true">No se puede deshacer.</param>
public sealed record TacharDatos(
    [Required(ErrorMessage = "Escribe lo que quieres borrar."), StringLength(200, MinimumLength = 3, ErrorMessage = "Escribe entre 3 y 200 caracteres.")] string Fragmento,
    [Required, MinLength(1, ErrorMessage = "Elige al menos un registro."), MaxLength(ServicioSupresiones.MaximoCoincidencias)] IReadOnlyList<RegistroElegido> Registros,
    bool Confirmo = false)
{
    /// <summary>Sin el contenido: ASP.NET escribe los argumentos de cada acción en su registro detallado.</summary>
    public override string ToString() => nameof(TacharDatos);
}

/// <summary>Confirma un borrado que no se puede deshacer.</summary>
/// <param name="Confirmo" example="true">No se puede deshacer.</param>
public sealed record ConfirmarBorrado(bool Confirmo = false);

/// <summary>La cuenta cuyos datos se borran.</summary>
/// <param name="UsuarioId">Cuenta de un cliente.</param>
/// <param name="Confirmo" example="true">No se puede deshacer.</param>
public sealed record BorrarCuenta(Guid UsuarioId, bool Confirmo = false);

/// <summary>Un archivo guardado de un equipo, para revisar si muestra a una persona.</summary>
/// <param name="Id">Archivo.</param>
/// <param name="TipoContenido" example="image/jpeg">Tipo.</param>
/// <param name="Tamano" example="182044">Tamaño en bytes.</param>
/// <param name="CreadoEn">Cuándo se subió.</param>
/// <param name="Empresa">La empresa que tenía el equipo.</param>
/// <param name="NumeroOrden" example="12">El servicio de la evidencia; null si es una foto del equipo.</param>
/// <param name="Descripcion">Descripción de la evidencia.</param>
/// <param name="EsFotoActual" example="false">Si es la foto que hoy muestra la ficha. Las anteriores también se guardan.</param>
/// <param name="Borrado" example="false">Si ya se reemplazó.</param>
public sealed record ArchivoDeEquipoDto(
    Guid Id, string TipoContenido, int Tamano, DateTimeOffset CreadoEn, string Empresa, long? NumeroOrden, string? Descripcion, bool EsFotoActual,
    bool Borrado);
