using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Adjuntos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos;

/// <summary>
/// Datos de ejemplo SOLO para desarrollo local. Todos son ficticios.
/// Las credenciales de prueba viven únicamente aquí (nunca en el README).
/// Solo se ejecuta con ASPNETCORE_ENVIRONMENT=Development y BaseDatos:SembrarDatosDesarrollo=true,
/// y solo si la base está vacía.
/// </summary>
public static class SeedDesarrollo
{
    // Credenciales de prueba (ficticias, solo desarrollo).
    public const string CorreoAdmin = "admin@vitaetech.test";
    public const string ContrasenaAdmin = "Admin-Desarrollo-2026";
    public const string CorreoClienteDosEmpresas = "laura.gomez@vitaetech.test";
    public const string CorreoClienteUnaEmpresa = "andres.rojas@vitaetech.test";
    public const string ContrasenaClientes = "Cliente-Desarrollo-2026";

    public static async Task EjecutarAsync(IServiceProvider servicios)
    {
        var db = servicios.GetRequiredService<VitaeDbContext>();
        var hasher = servicios.GetRequiredService<IPasswordHasher<Usuario>>();
        var log = servicios.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SeedDesarrollo));

        if (await db.Usuarios.IgnoreQueryFilters().AnyAsync())
        {
            log.LogInformation("Seed de desarrollo omitido: la base ya tiene usuarios");
            return;
        }

        var admin = Usuario(hasher, "Técnico Vitae (admin de prueba)", CorreoAdmin, ContrasenaAdmin, Rol.Admin);
        var laura = Usuario(hasher, "Laura Gómez (ficticia)", CorreoClienteDosEmpresas, ContrasenaClientes, Rol.Cliente);
        var andres = Usuario(hasher, "Andrés Rojas (ficticio)", CorreoClienteUnaEmpresa, ContrasenaClientes, Rol.Cliente);

        var trebol = new Empresa { Nombre = "Papelería El Trébol (ficticia)", Tipo = TipoEmpresa.Empresa, Contacto = "contacto@trebol.test" };
        var patitas = new Empresa { Nombre = "Veterinaria Patitas (ficticia)", Tipo = TipoEmpresa.Empresa, Contacto = "+57 300 000 0000" };
        var rojas = new Empresa { Nombre = "Andrés Rojas, persona natural (ficticia)", Tipo = TipoEmpresa.PersonaNatural, Contacto = "andres.rojas@vitaetech.test" };

        db.Usuarios.AddRange(admin, laura, andres);
        db.Empresas.AddRange(trebol, patitas, rojas);
        db.Membresias.AddRange(
            new Membresia { Usuario = laura, Empresa = trebol },
            new Membresia { Usuario = laura, Empresa = patitas },
            new Membresia { Usuario = andres, Empresa = rojas });

        // Fechas escalonadas para que la línea de vida tenga un orden creíble.
        var ahora = DateTimeOffset.UtcNow;
        // VT-PATI0001 es el más antiguo: aparece en el panel como equipo con más de seis meses sin servicio.
        var alta = ahora.AddDays(-30);
        var patitas2 = Equipo(patitas, admin, alta, "VT-PATI0002", TipoEquipo.Escritorio, "Lenovo", "ThinkCentre M70", "SN-PATI-0002", EstadoEquipo.DeBaja,
            Ficha("Intel Core i3-10105", 8, TipoAlmacenamiento.Hdd, 1000, "Windows 10 Pro", "22H2", "Inventario de farmacia", "Bodega",
                estadoFisico: EstadoFisico.Malo));
        patitas2.Eventos.Add(new EventoBaja
        {
            EmpresaId = patitas.Id,
            Fecha = ahora.AddDays(-2),
            AutorId = laura.Id,
            RolAutor = Rol.Cliente,
            Motivo = "Se reemplazó por un equipo nuevo; el disco duro presentaba fallas.",
        });
        var rojas2 = Equipo(rojas, andres, ahora.AddDays(-3), "VT-ROJA0002", TipoEquipo.Portatil, "Asus", "Vivobook 15", "SN-ROJA-0001", EstadoEquipo.Rechazado,
            ficha: null, queLePasa: "Va lento al abrir el programa de diseño.");
        rojas2.Eventos.Add(new EventoRechazo
        {
            EmpresaId = rojas.Id,
            Fecha = ahora.AddDays(-1),
            AutorId = admin.Id,
            RolAutor = Rol.Admin,
            Motivo = "Duplicado: este portátil ya está registrado como VT-ROJA0001 (mismo serial).",
        });

        var trebol1 = Equipo(trebol, admin, alta, "VT-TREB0001", TipoEquipo.Portatil, "Lenovo", "ThinkPad T14", "SN-TREB-0001", EstadoEquipo.Activo,
            Ficha("Intel Core i5-1235U", 16, TipoAlmacenamiento.Nvme, 512, "Windows 11 Pro", "24H2", "Contabilidad", "Área de contabilidad",
                ubicacion: "Oficina principal", licenciasAlDia: true));
        var internos = HistorialDeEjemplo(trebol1, admin, ahora);

        db.Equipos.AddRange(
            trebol1,
            Equipo(trebol, admin, alta, "VT-TREB0002", TipoEquipo.Escritorio, "HP", "ProDesk 400", "SN-TREB-0002", EstadoEquipo.Activo,
                Ficha("Intel Core i3-10100", 8, TipoAlmacenamiento.Ssd, 256, "Windows 10 Pro", "22H2", "Caja y facturación", "Caja",
                    ubicacion: "Mostrador", licenciasAlDia: true)),
            // Como lo registra un cliente: sin ficha y sin haber encontrado el serial.
            Equipo(trebol, laura, ahora.AddDays(-1), "VT-TREB0003", TipoEquipo.TodoEnUno, "HP", "ProOne 440 G9", null, EstadoEquipo.Pendiente,
                ficha: null, queLePasa: "Se demora mucho en encender y a veces la pantalla se queda en negro."),
            Equipo(patitas, admin, ahora.AddDays(-240), "VT-PATI0001", TipoEquipo.Portatil, "Dell", "Latitude 3440", "SN-PATI-0001", EstadoEquipo.Activo,
                Ficha("Intel Core i5-1335U", 16, TipoAlmacenamiento.Nvme, 512, "Windows 11 Pro", "24H2", "Historias clínicas veterinarias", "Consultorio")),
            patitas2,
            Equipo(rojas, admin, alta, "VT-ROJA0001", TipoEquipo.Portatil, "Asus", "Vivobook 15", "SN-ROJA-0001", EstadoEquipo.Activo,
                Ficha("AMD Ryzen 5 7520U", 8, TipoAlmacenamiento.Ssd, 512, "Windows 11 Home", "24H2", "Diseño gráfico", "Uso personal")),
            rojas2);

        await db.SaveChangesAsync();

        // La parte interna no tiene navegaciones (RNF-02): se agrega aparte, con los ids ya asignados.
        db.EventosInternos.AddRange(internos);
        AgregarImagenes(servicios, db, trebol1, admin);
        await db.SaveChangesAsync();
        log.LogInformation("Seed de desarrollo aplicado: 1 admin, 3 empresas, 2 clientes y 7 equipos con sus eventos (todo ficticio)");
    }

    /// <summary>
    /// La foto de VT-TREB0001 (con su evento, como si la subiera el técnico) y dos evidencias de su servicio entregado. Pasan
    /// por el mismo normalizador que las subidas reales.
    /// </summary>
    private static void AgregarImagenes(IServiceProvider servicios, VitaeDbContext db, Equipo equipo, Usuario admin)
    {
        var normalizador = servicios.GetRequiredService<NormalizadorArchivos>();
        var almacen = servicios.GetRequiredService<IAlmacenAdjuntos>();
        Adjunto Guardar(byte[] imagen, DestinoArchivo destino, DateTimeOffset fecha)
        {
            var (archivo, rechazo) = normalizador.Normalizar(imagen, destino);
            return almacen.Agregar(equipo.Id, equipo.EmpresaId, archivo ?? throw new InvalidOperationException(rechazo!.Detalle), admin.Id, fecha);
        }

        var servicio = equipo.Eventos.OfType<EventoServicio>().OrderBy(e => e.Fecha).First();
        var tratamiento = servicio.Servicio.Etapas.Single(e => e.Etapa == Etapa.Tratamiento).Fecha;
        db.Evidencias.AddRange(
            new Evidencia
            {
                ServicioId = servicio.Id,
                Tipo = TipoEvidencia.Foto,
                Descripcion = "Los dos módulos de memoria instalados",
                Adjunto = Guardar(ImagenesDeEjemplo.FotoMemoria(), DestinoArchivo.Foto, tratamiento),
                Fecha = tratamiento,
                AutorId = admin.Id,
            },
            new Evidencia
            {
                ServicioId = servicio.Id,
                Tipo = TipoEvidencia.Captura,
                Descripcion = "Resultado de la prueba de memoria después del cambio",
                Adjunto = Guardar(ImagenesDeEjemplo.CapturaPruebaMemoria(), DestinoArchivo.Captura, tratamiento.AddHours(1)),
                Fecha = tratamiento.AddHours(1),
                AutorId = admin.Id,
            });

        var fecha = tratamiento.AddDays(1);
        var foto = Guardar(ImagenesDeEjemplo.FotoPortatil(), DestinoArchivo.Foto, fecha);
        equipo.Ficha!.FotoAdjuntoId = foto.Id;
        db.Eventos.Add(new EventoCorreccion
        {
            EquipoId = equipo.Id,
            EmpresaId = equipo.EmpresaId,
            Fecha = fecha,
            AutorId = admin.Id,
            RolAutor = Rol.Admin,
            Correccion = new Correccion
            {
                Objetivo = ObjetivoCorreccion.Equipo,
                Motivo = "Se agregó la foto del equipo.",
                VersionAnterior = JsonSerializer.Serialize(new { ficha = new { fotoAdjuntoId = (Guid?)null } }),
                VersionNueva = JsonSerializer.Serialize(new { ficha = new { fotoAdjuntoId = foto.Id } }),
            },
        });
    }

    /// <summary>
    /// Historial de VT-TREB0001 con cinco eventos: alta, un servicio entregado con sus cuatro etapas, el cambio de RAM de
    /// ese servicio, una corrección de su diagnóstico y un servicio en curso. Devuelve la parte interna de los servicios.
    /// </summary>
    private static List<EventoInterno> HistorialDeEjemplo(Equipo equipo, Usuario admin, DateTimeOffset ahora)
    {
        EtapaServicio NuevaEtapa(Etapa etapa, DateTimeOffset fecha) => new() { Etapa = etapa, Fecha = fecha, AutorId = admin.Id };

        var inicio = ahora.AddDays(-20);
        var lento = new EventoServicio
        {
            EmpresaId = equipo.Empresa.Id,
            Fecha = inicio,
            AutorId = admin.Id,
            RolAutor = Rol.Admin,
            Servicio = new Servicio { LoQueBuscaCliente = "El portátil se pone lento al abrir el programa contable y a veces se congela." },
        };
        var diagnosticoConError = "Solo tiene 4 GB de RAM y el uso llega al 100 % con el programa contable y el navegador abiertos.";
        var diagnosticoCorregido = "Solo tiene 8 GB de RAM y el uso llega al 100 % con el programa contable y el navegador abiertos.";
        var solucion = "Ampliar la RAM a 16 GB con un módulo adicional de 8 GB.";
        lento.Servicio.Etapas.Add(NuevaEtapa(Etapa.Ingreso, inicio));
        var diagnostico = NuevaEtapa(Etapa.Diagnostico, inicio.AddHours(3));
        diagnostico.Diagnostico = diagnosticoConError;
        diagnostico.SolucionPropuesta = solucion;
        lento.Servicio.Etapas.Add(diagnostico);
        var tratamiento = NuevaEtapa(Etapa.Tratamiento, inicio.AddDays(1));
        tratamiento.LoQueSeHizo = "Se instaló un módulo de 8 GB DDR4 3200 en la ranura libre y se probó la memoria durante una hora.";
        tratamiento.Motivo = "Con 16 GB el programa contable deja de usar el archivo de paginación.";
        lento.Servicio.Etapas.Add(tratamiento);
        var entrega = NuevaEtapa(Etapa.Entrega, inicio.AddDays(2));
        entrega.Observacion = "Se entrega funcionando: el arranque y el programa contable responden con normalidad.";
        lento.Servicio.Etapas.Add(entrega);

        var ram = new EventoCambioComponente
        {
            EmpresaId = equipo.Empresa.Id,
            Fecha = inicio.AddDays(1),
            AutorId = admin.Id,
            RolAutor = Rol.Admin,
            Cambio = new CambioComponente
            {
                Servicio = lento.Servicio,
                Clase = ClaseCambio.Hardware,
                Componente = "Memoria RAM",
                Antes = "8 GB DDR4 (un módulo)",
                Despues = "16 GB DDR4 (dos módulos)",
                CampoFicha = CampoFicha.RamGb,
            },
        };

        var correccion = new EventoCorreccion
        {
            EmpresaId = equipo.Empresa.Id,
            Fecha = inicio.AddDays(3),
            AutorId = admin.Id,
            RolAutor = Rol.Admin,
            Correccion = new Correccion
            {
                Objetivo = ObjetivoCorreccion.Evento,
                EventoCorregido = lento,
                Motivo = "El diagnóstico decía 4 GB por un error de digitación; el equipo tenía 8 GB.",
                VersionAnterior = JsonSerializer.Serialize(new { etapa = "diagnostico", diagnostico = diagnosticoConError, solucionPropuesta = solucion }),
                VersionNueva = JsonSerializer.Serialize(new { etapa = "diagnostico", diagnostico = diagnosticoCorregido, solucionPropuesta = solucion }),
            },
        };

        var bateria = new EventoServicio
        {
            EmpresaId = equipo.Empresa.Id,
            Fecha = ahora.AddDays(-2),
            AutorId = admin.Id,
            RolAutor = Rol.Admin,
            Servicio = new Servicio { LoQueBuscaCliente = "Revisar por qué la batería dura menos de una hora." },
        };
        bateria.Servicio.Etapas.Add(NuevaEtapa(Etapa.Ingreso, bateria.Fecha));
        var diagnosticoBateria = NuevaEtapa(Etapa.Diagnostico, ahora.AddDays(-1));
        diagnosticoBateria.Diagnostico = "La batería conserva el 41 % de su capacidad original, según el informe de batería de Windows.";
        diagnosticoBateria.SolucionPropuesta = "Reemplazar la batería por una compatible de 3 celdas.";
        bateria.Servicio.Etapas.Add(diagnosticoBateria);

        foreach (var evento in new Evento[] { lento, ram, correccion, bateria })
        {
            equipo.Eventos.Add(evento);
        }

        return
        [
            new EventoInterno
            {
                EventoId = lento.Id,
                Notas = "Módulo comprado en el proveedor habitual, con garantía de un año.",
                Precio = 180_000,
                MinutosInvertidos = 90,
                Fecha = entrega.Fecha,
                AutorId = admin.Id,
            },
            new EventoInterno
            {
                EventoId = bateria.Id,
                Notas = "Cotizar la batería con dos proveedores antes de llamar al cliente.",
                MinutosInvertidos = 30,
                Fecha = diagnosticoBateria.Fecha,
                AutorId = admin.Id,
            },
        ];
    }

    private static Usuario Usuario(IPasswordHasher<Usuario> hasher, string nombre, string correo, string contrasena, Rol rol)
    {
        var usuario = new Usuario { Nombre = nombre, Correo = correo, Rol = rol };
        usuario.HashContrasena = hasher.HashPassword(usuario, contrasena);
        return usuario;
    }

    /// <summary>Un equipo con su evento de alta, firmado por quien lo registró.</summary>
    private static Equipo Equipo(Empresa empresa, Usuario registradoPor, DateTimeOffset fecha, string qr, TipoEquipo tipo, string marca,
        string modelo, string? serial, EstadoEquipo estado, FichaTecnica? ficha, string? codigoInterno = null, string? queLePasa = null) =>
        new()
        {
            Empresa = empresa,
            CodigoQr = qr,
            Tipo = tipo,
            Marca = marca,
            Modelo = modelo,
            Serial = serial,
            CodigoInterno = codigoInterno,
            Estado = estado,
            RegistradoPor = registradoPor.Id,
            RegistradoEn = fecha,
            Ficha = ficha,
            Eventos = { new EventoAlta { EmpresaId = empresa.Id, Fecha = fecha, AutorId = registradoPor.Id, RolAutor = registradoPor.Rol, QueLePasa = queLePasa } },
        };

    private static FichaTecnica Ficha(string procesador, int ramGb, TipoAlmacenamiento almacenamiento, int almacenamientoGb,
        string sistemaOperativo, string versionSo, string usoPrincipal, string asignadoA, string? ubicacion = null,
        bool? licenciasAlDia = null, EstadoFisico estadoFisico = EstadoFisico.Bueno) =>
        new()
        {
            Procesador = procesador,
            RamGb = ramGb,
            AlmacenamientoTipo = almacenamiento,
            AlmacenamientoGb = almacenamientoGb,
            SistemaOperativo = sistemaOperativo,
            VersionSo = versionSo,
            UsoPrincipal = usoPrincipal,
            AsignadoA = asignadoA,
            Ubicacion = ubicacion,
            LicenciasAlDia = licenciasAlDia,
            EstadoFisico = estadoFisico,
        };
}
