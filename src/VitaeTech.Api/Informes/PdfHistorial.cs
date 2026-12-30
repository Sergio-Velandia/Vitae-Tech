using System.Globalization;
using System.Text.Json;
using Net.Codecrete.QrCodeGenerator;
using SkiaSharp;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;

namespace VitaeTech.Api.Informes;

/// <summary>
/// PDF del historial de un equipo (CU-11): la marca, datos del técnico, QR, resumen, datos del equipo, ficha técnica y la línea de vida
/// completa, del evento más antiguo al más reciente (en la app va al revés: un documento se lee desde el principio). Se arma solo con los DTO que ven los dos roles, así que no puede llevar la parte interna
/// (RNF-02), ni siquiera cuando lo descarga el admin. Tampoco lleva "asignado a" ni nombres de personas: es un
/// documento que se imprime y circula (Ley 1581).
/// </summary>
internal static class PdfHistorial
{
    private const float AltoEncabezadoCorto = 30;
    private const float AltoPie = 24;

    /// <summary>34 mm: un módulo mide cerca de 1 mm y se lee con cualquier celular.</summary>
    private const float LadoQr = 96;

    /// <summary>La columna del QR y su enlace, a la derecha de la primera página.</summary>
    private const float AnchoColumnaQr = 140;

    /// <param name="equipo">Sus datos: los de hoy o, para la empresa anterior, los del día del traslado.</param>
    /// <param name="eventos">Los de una sola empresa, del más antiguo al más reciente.</param>
    /// <param name="urlFicha">La dirección del QR.</param>
    /// <param name="tecnico">Quien atiende el equipo.</param>
    /// <param name="ahora">Para el pie.</param>
    /// <param name="hasta">
    /// Solo en el documento de una empresa que ya no tiene el equipo: hasta cuándo llega. Va sin el QR ni el enlace, que ya no le
    /// abrirían, y no dice que hubo un traslado.
    /// </param>
    public static byte[] Generar(EquipoDto equipo, IReadOnlyList<EventoHistorialDto> eventos, string urlFicha, OpcionesTecnico tecnico,
        DateTimeOffset ahora, DateTimeOffset? hasta = null)
    {
        var maqueta = new MaquetaPdf(
            PapelPdf.Margen,
            PapelPdf.Margen + AltoEncabezadoCorto,
            PapelPdf.Alto - PapelPdf.Margen - AltoPie,
            (lienzo, pagina, total) => Marco(lienzo, pagina, total, equipo.CodigoQr, tecnico, ahora));

        Encabezado(maqueta, equipo, hasta is null ? urlFicha : null, tecnico, hasta);
        Resumen(maqueta, eventos);
        DatosDelEquipo(maqueta, equipo, conEstado: hasta is null);
        Ficha(maqueta, equipo);
        LineaDeVida(maqueta, equipo.CodigoQr, eventos, enLinea: hasta is null);

        var titulo = $"Historial del equipo {equipo.CodigoQr}";
        return MaquetaPdf.Documento(MaquetaPdf.Metadatos(titulo, "Hoja de vida del equipo: ficha técnica y línea de vida.", ahora), [maqueta]);
    }

    /// <summary>En todas las páginas, el pie; desde la segunda, un encabezado corto para no perder el equipo de vista.</summary>
    private static void Marco(SKCanvas lienzo, int pagina, int total, string codigo, OpcionesTecnico tecnico, DateTimeOffset ahora)
    {
        var derecha = PapelPdf.Margen + PapelPdf.AnchoUtil;
        if (pagina > 1)
        {
            Estilos.Secundario.Dibujar(lienzo, $"Historial del equipo {codigo}", PapelPdf.Margen, PapelPdf.Margen);
            var nombre = Estilos.Etiqueta.Envolver(tecnico.NombreComercial.Trim(), PapelPdf.AnchoUtil / 2);
            Estilos.Etiqueta.Dibujar(lienzo, nombre.Count == 1 ? nombre[0] : $"{nombre[0]}…", derecha, PapelPdf.Margen, SKTextAlign.Right);
            Lineas.Horizontal(lienzo, PapelPdf.Margen + 18, PapelPdf.Margen, derecha);
        }

        var pie = PapelPdf.Alto - PapelPdf.Margen - 14;
        Lineas.Horizontal(lienzo, pie - 4, PapelPdf.Margen, derecha);
        Estilos.Secundario.Dibujar(lienzo, $"{TextosPdf.NotaHora} Generado con Vitae Tech el {TextosPdf.FechaHora(ahora)}.", PapelPdf.Margen, pie);
        Estilos.Secundario.Dibujar(lienzo, $"Página {pagina} de {total}", derecha, pie, SKTextAlign.Right);
    }

    /// <summary>
    /// A la izquierda, quién atiende el equipo y qué documento es; a la derecha, el QR que abre la ficha en la app, donde
    /// están las evidencias, con su enlace debajo para quien no pueda escanearlo.
    /// </summary>
    private static void Encabezado(MaquetaPdf maqueta, EquipoDto equipo, string? urlFicha, OpcionesTecnico tecnico, DateTimeOffset? hasta)
    {
        const float espacioTrasMarca = 10;
        const float espacioTrasTecnico = 14;
        // 12 puntos: los cuatro módulos en blanco que un lector necesita alrededor del QR.
        const float espacioTrasQr = 12;
        const float anchoIzquierda = PapelPdf.AnchoUtil - AnchoColumnaQr - 20;
        const float derecha = PapelPdf.Margen + PapelPdf.AnchoUtil;

        var lineasTecnico = PiezasPdf.Tecnico(tecnico, anchoIzquierda);
        List<(string Texto, Estilo Estilo)> lineasTitulo =
        [
            ("Historial del equipo", Estilos.Titulo),
            (equipo.CodigoQr, Estilos.MonoGrande),
            .. Estilos.Cuerpo.Envolver($"{TextosPdf.Nombre(equipo.Tipo)} {equipo.Marca} {equipo.Modelo}, de {equipo.EmpresaNombre}", anchoIzquierda)
                .Select(l => (l, Estilos.Cuerpo)),
            .. hasta is { } limite ? [($"Registros hasta el {TextosPdf.Fecha(limite)}", Estilos.Cuerpo)] : Array.Empty<(string, Estilo)>(),
        ];
        var enlace = urlFicha is null ? [] : LineasDelEnlace(urlFicha);
        var qr = urlFicha is null ? null : QrCode.EncodeText(urlFicha, QrCode.Ecc.Quartile);

        var altoIzquierda = lineasTecnico.Concat(lineasTitulo).Sum(l => l.Estilo.AltoLinea) + espacioTrasTecnico + PiezasPdf.AltoMarca + espacioTrasMarca;
        var altoDerecha = qr is null ? 0 : LadoQr + espacioTrasQr + (enlace.Count * Estilos.MonoPequeno.AltoLinea) + Estilos.Secundario.AltoLinea;
        maqueta.Bloque(Math.Max(altoIzquierda, altoDerecha), (lienzo, y) =>
        {
            PiezasPdf.DibujarMarca(lienzo, PapelPdf.Margen, y);
            var arriba = y + PiezasPdf.AltoMarca + espacioTrasMarca;
            foreach (var (texto, estilo) in lineasTecnico)
            {
                estilo.Dibujar(lienzo, texto, PapelPdf.Margen, arriba);
                arriba += estilo.AltoLinea;
            }

            arriba += espacioTrasTecnico;
            foreach (var (texto, estilo) in lineasTitulo)
            {
                estilo.Dibujar(lienzo, texto, PapelPdf.Margen, arriba);
                arriba += estilo.AltoLinea;
            }

            if (qr is null)
            {
                return;
            }

            PiezasPdf.Qr(lienzo, qr, derecha - LadoQr, y, LadoQr);
            lienzo.DrawUrlAnnotation(SKRect.Create(derecha - LadoQr, y, LadoQr, LadoQr), urlFicha);
            arriba = y + LadoQr + espacioTrasQr;
            foreach (var linea in enlace)
            {
                var ancho = Estilos.MonoPequeno.Medir(linea);
                Estilos.MonoPequeno.Dibujar(lienzo, linea, derecha, arriba, SKTextAlign.Right);
                lienzo.DrawUrlAnnotation(SKRect.Create(derecha - ancho, arriba, ancho, Estilos.MonoPequeno.AltoLinea), urlFicha);
                arriba += Estilos.MonoPequeno.AltoLinea;
            }

            Estilos.Secundario.Dibujar(lienzo, "En línea, con las evidencias", derecha, arriba, SKTextAlign.Right);
        });

        maqueta.Regla(10, 14, deMarca: true);
    }

    /// <summary>El enlace en una línea si cabe; si no, partido antes de "/equipos/", donde menos estorba para copiarlo.</summary>
    private static List<string> LineasDelEnlace(string url)
    {
        var corte = url.LastIndexOf("/equipos/", StringComparison.Ordinal);
        return Estilos.MonoPequeno.Medir(url) <= AnchoColumnaQr || corte <= 0
            ? Estilos.MonoPequeno.Envolver(url, AnchoColumnaQr)
            : [.. Estilos.MonoPequeno.Envolver(url[..corte], AnchoColumnaQr), .. Estilos.MonoPequeno.Envolver(url[corte..], AnchoColumnaQr)];
    }

    /// <summary>Lo primero que se busca en un historial: cuántos servicios tuvo, cuándo fue el último y si hay uno en curso.</summary>
    private static void Resumen(MaquetaPdf maqueta, IReadOnlyList<EventoHistorialDto> eventos)
    {
        var servicios = eventos.Select(e => e.Servicio).OfType<ServicioDto>().ToList();
        var ultimo = servicios.Where(s => s.Entregado)
            .Select(s => (s.NumeroOrden, Entrega: s.Etapas.Single(e => e.Etapa == Dominio.Etapa.Entrega).Fecha))
            .OrderBy(s => s.Entrega)
            .Cast<(long NumeroOrden, DateTimeOffset Entrega)?>()
            .LastOrDefault();

        Seccion(maqueta, "Resumen");
        maqueta.Fila("Servicios realizados", servicios.Count(s => s.Entregado).ToString(CultureInfo.InvariantCulture));
        maqueta.Fila("Último servicio", ultimo is { } u
            ? $"N.º {TextosPdf.NumeroOrden(u.NumeroOrden)}, entregado el {TextosPdf.Fecha(u.Entrega)}"
            : servicios.Count == 0 ? "Sin servicios todavía" : null);
        if (servicios.FirstOrDefault(s => !s.Entregado) is { } enCurso)
        {
            maqueta.Fila("Servicio en curso", $"N.º {TextosPdf.NumeroOrden(enCurso.NumeroOrden)}, desde el "
                + $"{TextosPdf.Fecha(enCurso.Fecha)}, en {TextosPdf.Nombre(enCurso.EtapaActual)}");
        }

        maqueta.Espacio(12);
    }

    private static void Seccion(MaquetaPdf maqueta, string titulo, float? contenidoMinimo = null)
    {
        // El título no queda solo al pie de la página: necesita espacio para él y unas líneas de contenido.
        maqueta.Asegurar(Estilos.Seccion.AltoLinea + 4 + (contenidoMinimo ?? (3 * Estilos.Cuerpo.AltoLinea)));
        maqueta.Texto(titulo, Estilos.Seccion);
        maqueta.Espacio(4);
    }

    private static void DatosDelEquipo(MaquetaPdf maqueta, EquipoDto equipo, bool conEstado)
    {
        Seccion(maqueta, "Datos del equipo");
        maqueta.DosColumnas(
            ("Código VT", equipo.CodigoQr, Estilos.Mono),
            ("Estado", conEstado ? TextosPdf.Nombre(equipo.Estado) : null, null),
            ("Tipo", TextosPdf.Nombre(equipo.Tipo), null),
            ("Marca", equipo.Marca, null),
            ("Modelo", equipo.Modelo, null),
            ("Serial", equipo.Serial, Estilos.Mono),
            ("Código interno", equipo.CodigoInterno, Estilos.Mono),
            ("Empresa", equipo.EmpresaNombre, null),
            // El documento es de una sola empresa: si el equipo le llegó de otra, no dice cuándo se registró, ni siquiera si lo saca el técnico.
            (equipo.EnLaEmpresaDesde == equipo.RegistradoEn ? "Registrado el" : "En esta empresa desde", TextosPdf.Fecha(equipo.EnLaEmpresaDesde), null));
        maqueta.Espacio(12);
    }

    private static void Ficha(MaquetaPdf maqueta, EquipoDto equipo)
    {
        Seccion(maqueta, "Ficha técnica");
        if (equipo.Ficha is not { } ficha)
        {
            maqueta.Texto(equipo.Estado == EstadoEquipo.Activo
                ? "Este equipo se registró antes de la ficha técnica y todavía no la tiene."
                : "Este equipo no llegó a tener ficha técnica.", Estilos.Secundario);
            maqueta.Espacio(12);
            return;
        }

        // "Asignado a" no va: puede nombrar a una persona y el documento circula. Se consulta en la app.
        maqueta.DosColumnas(
            ("Procesador", ficha.Procesador, null),
            ("RAM", $"{ficha.RamGb} GB", null),
            ("Almacenamiento", $"{ficha.AlmacenamientoGb} GB {TextosPdf.Nombre(ficha.AlmacenamientoTipo)}", null),
            ("Sistema operativo", $"{ficha.SistemaOperativo} {ficha.VersionSo}", null),
            ("Uso principal", ficha.UsoPrincipal, null),
            ("Ubicación", ficha.Ubicacion, null),
            ("Horario de uso", ficha.HorarioUso, null),
            ("Placa base", ficha.PlacaBase, null),
            ("Gráfica", ficha.Grafica, null),
            ("Fuente de poder", ficha.Fuente, null),
            ("Red", ficha.Red, null),
            ("Periféricos", ficha.Perifericos, null),
            ("Software principal", ficha.SoftwarePrincipal, null),
            ("Antivirus", ficha.Antivirus, null),
            ("Licencias al día", ficha.LicenciasAlDia is { } licencias ? TextosPdf.SiNo(licencias) : null, null),
            ("Estado físico", ficha.EstadoFisico is { } estado ? TextosPdf.Nombre(estado) : null, null),
            ("Fecha de compra", ficha.FechaCompra is { } compra ? TextosPdf.Fecha(compra) : null, null),
            ("Garantía hasta", ficha.GarantiaHasta is { } garantia ? TextosPdf.Fecha(garantia) : null, null));
        maqueta.Espacio(12);
    }

    private static void LineaDeVida(MaquetaPdf maqueta, string codigo, IReadOnlyList<EventoHistorialDto> eventos, bool enLinea)
    {
        // El comienzo de un evento (la regla, su fecha, su título y unas líneas) va junto, para que ni la regla ni el título
        // de la sección queden solos al pie de una página.
        const float espacioRegla = 4, trasRegla = 8;
        static float Comienzo(EventoHistorialDto evento) => espacioRegla + trasRegla + (evento.Servicio is null ? AltoTitulo : AltoTituloServicio);
        Seccion(maqueta, "Línea de vida", Estilos.Secundario.AltoLinea + 6 + (eventos.Count > 0 ? Comienzo(eventos[0]) : 0));
        maqueta.Texto(eventos.Count == 1
            ? "1 evento."
            : $"{eventos.Count} eventos, del más antiguo al más reciente.", Estilos.Secundario);
        if (eventos.Any(e => e.Tipo == TipoEvento.Traslado))
        {
            // Sin contarlos ni decir de quién son.
            maqueta.Texto("Este equipo tiene registros de cuando estuvo en otra empresa. No se incluyen.", Estilos.Secundario);
        }

        maqueta.Espacio(6);

        // Una corrección dice qué corrigió: un servicio (por su número) o un cambio de componente.
        var porId = eventos.ToDictionary(e => e.Id);
        foreach (var evento in eventos)
        {
            maqueta.Asegurar(Comienzo(evento));
            if (!maqueta.AlComienzo)
            {
                maqueta.Regla(espacioRegla, trasRegla);
            }

            switch (evento.Tipo)
            {
                case TipoEvento.Servicio when evento.Servicio is { } servicio:
                    Servicio(maqueta, evento, servicio, enLinea);
                    break;
                case TipoEvento.CambioComponente when evento.Cambio is { } movida && movida.EquipoCodigo != codigo:
                    PiezaMovida(maqueta, evento, movida, salio: movida.EquipoOrigenCodigo == codigo);
                    break;
                case TipoEvento.CambioComponente when evento.Cambio is { } cambio:
                    Cambio(maqueta, evento, cambio);
                    break;
                case TipoEvento.Correccion when evento.Correccion is { } correccion:
                    Correccion(maqueta, evento, correccion, porId);
                    break;
                default:
                    Simple(maqueta, evento);
                    break;
            }
        }
    }

    /// <summary>Lo que ocupan la fecha, el título de un evento y su primer campo: la etiqueta y dos líneas.</summary>
    private static readonly float AltoTitulo =
        Estilos.Secundario.AltoLinea + Estilos.Subseccion.AltoLinea + Estilos.Etiqueta.AltoLinea + (2 * Estilos.Cuerpo.AltoLinea);

    /// <summary>En un servicio, el título lleva el sello al lado y debajo empieza su primera etapa.</summary>
    private static readonly float AltoTituloServicio =
        Estilos.Secundario.AltoLinea + Lineas.MedidaSello(entregado: true, 9).Height + 6 + (3 * Estilos.Cuerpo.AltoLinea);

    /// <summary>La fecha y, solo si no fue el técnico, que es lo normal, quién lo registró.</summary>
    private static string CuandoYQuien(EventoHistorialDto evento) =>
        evento.RolAutor == Rol.Admin
            ? TextosPdf.FechaHora(evento.Fecha)
            : $"{TextosPdf.FechaHora(evento.Fecha)}. Lo registró {TextosPdf.Quien(evento.RolAutor)}.";

    /// <summary>Fecha en una línea pequeña y el título del evento debajo.</summary>
    private static void TituloEvento(MaquetaPdf maqueta, EventoHistorialDto evento, string titulo)
    {
        maqueta.Asegurar(AltoTitulo);
        maqueta.Texto(CuandoYQuien(evento), Estilos.Secundario);
        maqueta.Texto(titulo, Estilos.Subseccion);
    }

    private static void Simple(MaquetaPdf maqueta, EventoHistorialDto evento)
    {
        switch (evento.Tipo)
        {
            case TipoEvento.Alta:
                TituloEvento(maqueta, evento, "Alta");
                maqueta.Texto("Registro del equipo en Vitae Tech.", Estilos.Cuerpo);
                maqueta.Campo("Qué le pasaba al equipo", evento.QueLePasa);
                break;
            case TipoEvento.Confirmacion:
                TituloEvento(maqueta, evento, "Confirmación");
                maqueta.Texto(evento.VersionAnterior switch
                {
                    null => "El técnico revisó el registro y activó el equipo.",
                    // Lo normal en un registro del cliente: la ficha la completa el técnico.
                    { } version when version.GetProperty("ficha").ValueKind == JsonValueKind.Null =>
                        "El técnico revisó el registro, completó la ficha técnica y activó el equipo.",
                    _ => "El técnico revisó el registro, ajustó algunos datos y activó el equipo.",
                }, Estilos.Cuerpo);
                break;
            case TipoEvento.Rechazo:
                TituloEvento(maqueta, evento, "Rechazo");
                maqueta.Campo("Motivo", evento.Motivo);
                break;
            case TipoEvento.Baja:
                TituloEvento(maqueta, evento, "Baja");
                maqueta.Campo("Motivo", evento.Motivo);
                break;
            case TipoEvento.Traslado:
                TituloEvento(maqueta, evento, "Traslado");
                maqueta.Texto("El equipo llegó a esta empresa.", Estilos.Cuerpo);
                maqueta.Campo("Cómo llegó", evento.Traslado?.Diagnostico);
                break;
            default:
                TituloEvento(maqueta, evento, "Evento");
                break;
        }

        maqueta.Espacio(6);
    }

    private static void Servicio(MaquetaPdf maqueta, EventoHistorialDto evento, ServicioDto servicio, bool enLinea)
    {
        var sello = Lineas.MedidaSello(servicio.Entregado, 9);
        maqueta.Asegurar(AltoTituloServicio);
        maqueta.Texto(CuandoYQuien(evento), Estilos.Secundario);
        var alto = Math.Max(Estilos.Subseccion.AltoLinea, sello.Height + 6);
        maqueta.Bloque(alto, (lienzo, y) =>
        {
            // Solo el número va en rojo, como en el talonario.
            Estilos.Subseccion.Dibujar(lienzo, "Servicio N.º", PapelPdf.Margen, y);
            var x = PapelPdf.Margen + Estilos.Subseccion.Medir("Servicio N.º ");
            Estilos.NumeroPequeno.Dibujar(lienzo, TextosPdf.NumeroOrden(servicio.NumeroOrden), x, y);
            Lineas.Sello(lienzo, servicio.Entregado, PapelPdf.Margen + PapelPdf.AnchoUtil - 4, y, 9);
        });
        maqueta.Continuacion = (Estilos.Subseccion.AltoLinea + 6, (lienzo, y) =>
        {
            Estilos.Subseccion.Dibujar(lienzo, "Servicio N.º", PapelPdf.Margen, y);
            var x = PapelPdf.Margen + Estilos.Subseccion.Medir("Servicio N.º ");
            var numero = TextosPdf.NumeroOrden(servicio.NumeroOrden);
            Estilos.NumeroPequeno.Dibujar(lienzo, numero, x, y);
            Estilos.Subseccion.Dibujar(lienzo, ", continuación", x + Estilos.NumeroPequeno.Medir(numero), y);
        }
        );

        foreach (var etapa in servicio.Etapas)
        {
            Etapa(maqueta, etapa, servicio);
        }

        Evidencias(maqueta, servicio.Evidencias, enLinea);
        maqueta.Continuacion = null;
        maqueta.Espacio(6);
    }

    /// <summary>
    /// Una etapa con su nombre, su fecha y sus textos; lo que buscaba el cliente va en el Ingreso, donde se registró. Los
    /// cambios de componente van aparte, como eventos de la línea de vida.
    /// </summary>
    private static void Etapa(MaquetaPdf maqueta, EtapaDto etapa, ServicioDto servicio)
    {
        var cambios = servicio.Cambios.Count;
        const float sangria = 12;
        maqueta.Asegurar(Estilos.Subseccion.AltoLinea + Estilos.Etiqueta.AltoLinea + (2 * Estilos.Cuerpo.AltoLinea));
        maqueta.Bloque(Estilos.Subseccion.AltoLinea, (lienzo, y) =>
        {
            Estilos.Subseccion.Dibujar(lienzo, TextosPdf.Nombre(etapa.Etapa), PapelPdf.Margen + sangria, y);
            Estilos.Secundario.Dibujar(lienzo, TextosPdf.FechaHora(etapa.Fecha), PapelPdf.Margen + PapelPdf.AnchoUtil, y + 1, SKTextAlign.Right);
        });
        if (etapa.Corregida)
        {
            maqueta.Texto(TextosPdf.EtapaCorregida, Estilos.Secundario, sangria);
        }

        if (etapa.Etapa == Dominio.Etapa.Ingreso)
        {
            maqueta.Campo("Lo que busca el cliente", servicio.LoQueBuscaCliente, sangria);
        }

        // Sin etiqueta: el título de la etapa ya dice "Diagnóstico".
        maqueta.Campo(null, etapa.Diagnostico, sangria);
        maqueta.Campo("Solución propuesta", etapa.SolucionPropuesta, sangria);
        maqueta.Campo("Lo que se hizo", etapa.LoQueSeHizo, sangria);
        maqueta.Campo("Por qué se hizo", etapa.Motivo, sangria);
        if (etapa.Etapa == Dominio.Etapa.Tratamiento && cambios > 0)
        {
            maqueta.Texto(cambios == 1
                ? "Se registró 1 cambio de componente o de software: aparece en la línea de vida."
                : $"Se registraron {cambios} cambios de componente o de software: aparecen en la línea de vida.", Estilos.Secundario, sangria);
        }

        maqueta.Campo("Observación", etapa.Observacion, sangria);
        maqueta.Espacio(6);
    }

    private static void Evidencias(MaquetaPdf maqueta, IReadOnlyList<EvidenciaDto> evidencias, bool enLinea)
    {
        if (evidencias.Count == 0)
        {
            return;
        }

        const float sangria = 12;
        maqueta.Asegurar(Estilos.Etiqueta.AltoLinea + Estilos.Cuerpo.AltoLinea);
        maqueta.Texto(enLinea ? "Evidencias (los archivos están en la versión en línea)" : "Evidencias (los archivos los conserva el técnico)",
            Estilos.Etiqueta, sangria);
        foreach (var evidencia in evidencias)
        {
            var descripcion = string.IsNullOrWhiteSpace(evidencia.Descripcion) ? string.Empty : $": {evidencia.Descripcion.Trim()}";
            maqueta.Texto($"{TextosPdf.Nombre(evidencia.Tipo)}, {TextosPdf.Fecha(evidencia.Fecha)}{descripcion}", Estilos.Cuerpo, sangria);
        }
    }

    private static void Cambio(MaquetaPdf maqueta, EventoHistorialDto evento, CambioDto cambio)
    {
        var clase = cambio.Clase == ClaseCambio.Hardware ? "hardware" : "software";
        TituloEvento(maqueta, evento, "Cambio de componente");
        var servicio = cambio.NumeroOrden is { } numero ? $", en el servicio N.º {TextosPdf.NumeroOrden(numero)}" : string.Empty;
        var corregido = cambio.Corregido ? " Se corrigió después: la corrección está en la línea de vida." : string.Empty;
        maqueta.Texto($"{cambio.Componente} ({clase}){servicio}.{corregido}", Estilos.Cuerpo);
        maqueta.Fila("Antes", cambio.Antes);
        maqueta.Fila("Después", cambio.Despues);
        maqueta.Fila("Ficha actualizada", cambio.CampoFicha is { } campo ? TextosPdf.Nombre(campo) : null);
        maqueta.Fila("La pieza salió de", cambio.EquipoOrigenCodigo, Estilos.Mono);
        maqueta.Fila("La pieza fue a", cambio.EquipoDestinoCodigo, Estilos.Mono);
        maqueta.Espacio(6);
    }

    /// <summary>Un cambio hecho en otro equipo que se llevó una pieza de este o le dejó una.</summary>
    private static void PiezaMovida(MaquetaPdf maqueta, EventoHistorialDto evento, CambioDto cambio, bool salio)
    {
        TituloEvento(maqueta, evento, salio ? "Pieza que salió de este equipo" : "Pieza que llegó de otro equipo");
        // El otro equipo puede ser hoy de otra empresa: entonces ni su código ni su servicio llegan hasta aquí.
        var donde = cambio is { EquipoCodigo: { } codigo, NumeroOrden: { } numero }
            ? $"{codigo} en el servicio N.º {TextosPdf.NumeroOrden(numero)} de ese equipo."
            : "otro equipo, en un servicio de ese equipo.";
        maqueta.Texto($"{cambio.Componente}. {(salio ? "Pasó a" : "Vino de")} {donde}", Estilos.Cuerpo);
        maqueta.Fila("Pieza", salio ? cambio.Despues : cambio.Antes);
        maqueta.Espacio(6);
    }

    private static void Correccion(MaquetaPdf maqueta, EventoHistorialDto evento, CorreccionDto correccion,
        Dictionary<Guid, EventoHistorialDto> porId)
    {
        var cambios = Cambios(correccion).ToList();
        // Poner o cambiar la foto se guarda como una corrección de la ficha, pero no corrige ningún error.
        if (cambios is [("fotoAdjuntoId", var fotoAnterior, _)] && correccion.DatosPersonales.Count == 0)
        {
            var esNueva = fotoAnterior.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined;
            TituloEvento(maqueta, evento, esNueva ? "Foto agregada" : "Foto cambiada");
            maqueta.Texto(correccion.Motivo, Estilos.Cuerpo);
            maqueta.Espacio(6);
            return;
        }

        TituloEvento(maqueta, evento, "Corrección");
        maqueta.Campo("Qué corrige", QueCorrige(correccion, porId));
        maqueta.Campo("Motivo", correccion.Motivo);

        // Lo registrado no se edita: la corrección guarda cómo estaba y cómo quedó cada campo.
        var campos = cambios.Select(c =>
        {
            var (antes, ahora) = (TextosPdf.ValorCampo(c.Clave, c.Antes), TextosPdf.ValorCampo(c.Clave, c.Ahora));
            return (Nombre: TextosPdf.NombreCampo(c.Clave), antes, ahora, Diferencias: DiferenciasTexto.Comparar(antes, ahora));
        }).ToList();
        if (campos.Any(c => c.Diferencias is not null))
        {
            maqueta.Texto("Tachado, lo que se quitó. En negrita y subrayado, lo que se agregó.", Estilos.Secundario);
        }

        foreach (var (nombre, antes, ahora, diferencias) in campos)
        {
            // Si cambió casi todo, marcar palabra por palabra estorba: van los dos textos sin marcas, como en la app.
            var (tramosAntes, tramosAhora) = diferencias ?? (SinMarcas(antes), SinMarcas(ahora));
            maqueta.FilaCorregida(nombre, tramosAntes, tramosAhora);
        }

        // Los datos personales corregidos ("asignado a") no se imprimen: se consultan en la app.
        maqueta.Espacio(6);
    }

    private static List<(string, Marca)> SinMarcas(string texto) => [.. DiferenciasTexto.Palabras(texto).Select(p => (p, Marca.Igual))];

    private static string QueCorrige(CorreccionDto correccion, Dictionary<Guid, EventoHistorialDto> porId)
    {
        if (correccion.Objetivo == ObjetivoCorreccion.Equipo)
        {
            return "Datos del equipo";
        }

        var etapa = correccion.VersionNueva.TryGetProperty(VersionVigente.ClaveEtapa, out var valor) && valor.GetString() is { } texto
            ? TextosPdf.Nombre(Datos.ConvertidorEnumSnakeCase<Dominio.Etapa>.DesdeTexto(texto))
            : null;
        return correccion.EventoCorregidoId is { } id && porId.TryGetValue(id, out var corregido)
            ? corregido switch
            {
                { Servicio: { } s } => $"{etapa ?? "Datos"} del servicio N.º {TextosPdf.NumeroOrden(s.NumeroOrden)}",
                { Cambio: { } c } => $"Cambio de {c.Componente}{(c.NumeroOrden is { } numero ? $" del servicio N.º {TextosPdf.NumeroOrden(numero)}" : string.Empty)}",
                _ => "Un evento anterior",
            }
            : "Un evento anterior";
    }

    /// <summary>
    /// Los campos que cambió una corrección, con su valor anterior y el nuevo. Las versiones de una corrección del
    /// equipo traen dos secciones ("identificacion" y "ficha"); las de un evento, los campos directamente.
    /// </summary>
    private static IEnumerable<(string Clave, JsonElement Antes, JsonElement Ahora)> Cambios(CorreccionDto correccion)
    {
        IEnumerable<(string, JsonElement, JsonElement)> Campos(JsonElement antes, JsonElement ahora) =>
            ahora.ValueKind != JsonValueKind.Object
                ? []
                : ahora.EnumerateObject()
                    .Where(p => p.Name != VersionVigente.ClaveEtapa)
                    .Select(p => (p.Name, antes.ValueKind == JsonValueKind.Object && antes.TryGetProperty(p.Name, out var a) ? a : default, p.Value))
                    // Un campo que quedó igual no es parte de lo corregido.
                    .Where(c => c.Item2.ValueKind == JsonValueKind.Undefined || !JsonElement.DeepEquals(c.Item2, c.Item3));

        if (correccion.Objetivo == ObjetivoCorreccion.Equipo)
        {
            return correccion.VersionNueva.EnumerateObject().SelectMany(seccion =>
                Campos(correccion.VersionAnterior.TryGetProperty(seccion.Name, out var a) ? a : default, seccion.Value));
        }

        return Campos(correccion.VersionAnterior, correccion.VersionNueva);
    }
}
