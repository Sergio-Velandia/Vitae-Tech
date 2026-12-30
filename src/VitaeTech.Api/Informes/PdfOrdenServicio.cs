using SkiaSharp;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;

namespace VitaeTech.Api.Informes;

/// <summary>Las copias de una orden de servicio, en papel blanco y distinguidas por una franja de color.</summary>
internal enum CopiaOrden
{
    Cliente,
    Tecnico,
    Archivo,
}

/// <summary>
/// Orden de servicio para imprimir y firmar (capa B de la identidad). Identifica a las dos partes: arriba el técnico
/// (sus datos de <see cref="OpcionesTecnico"/>) y en "Cliente y equipo" la empresa o persona natural cliente. Lleva el
/// número consecutivo en rojo, el sello EN CURSO (borde simple) o ENTREGADO (borde doble), lo registrado en cada
/// etapa y dos espacios de firma. Sin precio, que es parte interna, y sin nombres de quienes registraron las etapas ni
/// "asignado a". Como el historial, se arma solo con los DTO que ven los dos roles.
/// </summary>
internal static class PdfOrdenServicio
{
    private const float AltoEncabezadoCorto = 30;
    private const float AltoPie = 24;
    private const float AltoFirmas = 56;

    public static byte[] Generar(EquipoDto equipo, ServicioDto servicio, IReadOnlyList<CopiaOrden> copias, OpcionesTecnico tecnico,
        DateTimeOffset ahora)
    {
        var numero = TextosPdf.NumeroOrden(servicio.NumeroOrden);
        var asunto = copias.Count == 1
            ? $"Copia: {Nombre(copias[0])}."
            : $"Copias: {string.Join(", ", copias.Select(Nombre))}.";
        return MaquetaPdf.Documento(
            MaquetaPdf.Metadatos($"Orden de servicio N.º {numero}", asunto, ahora),
            copias.Select(copia => Copia(equipo, servicio, copia, tecnico, ahora)));
    }

    public static string Nombre(CopiaOrden copia) => copia switch
    {
        CopiaOrden.Cliente => "cliente",
        CopiaOrden.Tecnico => "técnico",
        _ => "archivo",
    };

    private static SKColor Franja(CopiaOrden copia) => copia switch
    {
        CopiaOrden.Cliente => PapelPdf.AzulVitae,
        CopiaOrden.Tecnico => PapelPdf.FranjaTecnico,
        _ => PapelPdf.FranjaArchivo,
    };

    private static MaquetaPdf Copia(EquipoDto equipo, ServicioDto servicio, CopiaOrden copia, OpcionesTecnico tecnico, DateTimeOffset ahora)
    {
        var numero = TextosPdf.NumeroOrden(servicio.NumeroOrden);
        var maqueta = new MaquetaPdf(
            PapelPdf.Margen,
            PapelPdf.Margen + AltoEncabezadoCorto,
            PapelPdf.Alto - PapelPdf.Margen - AltoPie,
            (lienzo, pagina, total) => Marco(lienzo, pagina, total, numero, copia, ahora));

        Encabezado(maqueta, servicio, numero, copia, tecnico);
        ClienteYEquipo(maqueta, equipo);
        Etapas(maqueta, servicio);
        Firmas(maqueta);
        return maqueta;
    }

    /// <summary>La franja de la copia en cada página, el encabezado corto desde la segunda y el pie.</summary>
    private static void Marco(SKCanvas lienzo, int pagina, int total, string numero, CopiaOrden copia, DateTimeOffset ahora)
    {
        var derecha = PapelPdf.Margen + PapelPdf.AnchoUtil;
        using (var franja = new SKPaint { Color = Franja(copia), IsAntialias = true })
        {
            // Dentro del área imprimible: una franja a sangre se perdería en muchas impresoras.
            lienzo.DrawRect(SKRect.Create(PapelPdf.Margen, 34, PapelPdf.AnchoUtil, 5), franja);
        }

        if (pagina > 1)
        {
            Estilos.Secundario.Dibujar(lienzo, $"Orden de servicio N.º {numero}", PapelPdf.Margen, PapelPdf.Margen);
            Estilos.Etiqueta.Dibujar(lienzo, $"Copia: {Nombre(copia)}", derecha, PapelPdf.Margen, SKTextAlign.Right);
            Lineas.Horizontal(lienzo, PapelPdf.Margen + 18, PapelPdf.Margen, derecha);
        }

        var pie = PapelPdf.Alto - PapelPdf.Margen - 14;
        Lineas.Horizontal(lienzo, pie - 4, PapelPdf.Margen, derecha);
        Estilos.Secundario.Dibujar(lienzo, $"Copia: {Nombre(copia)}. {TextosPdf.NotaHora} Generada con Vitae Tech el {TextosPdf.FechaHora(ahora)}.",
            PapelPdf.Margen, pie);
        Estilos.Secundario.Dibujar(lienzo, $"Página {pagina} de {total}", derecha, pie, SKTextAlign.Right);
    }

    /// <summary>
    /// A la izquierda, quién presta el servicio (nombre comercial, teléfono, correo y NIT/RUT si lo hay), el título, la
    /// etapa y la fecha de ingreso; a la derecha, el número, la copia y el sello.
    /// </summary>
    private static void Encabezado(MaquetaPdf maqueta, ServicioDto servicio, string numero, CopiaOrden copia, OpcionesTecnico tecnico)
    {
        var derecha = PapelPdf.Margen + PapelPdf.AnchoUtil;
        var etapa = TextosPdf.Nombre(servicio.EtapaActual);
        // La columna izquierda no invade la del número y el sello.
        const float anchoIzquierda = PapelPdf.AnchoUtil - 180;
        var lineas = PiezasPdf.Tecnico(tecnico, anchoIzquierda);
        var altoTecnico = lineas.Sum(l => l.Estilo.AltoLinea);
        var altoIzquierda = PiezasPdf.AltoMarca + 6 + altoTecnico + 6 + Estilos.Titulo.AltoLinea + 4 + Estilos.Cuerpo.AltoLinea;

        maqueta.Bloque(Math.Max(altoIzquierda, 80), (lienzo, y) =>
        {
            PiezasPdf.DibujarMarca(lienzo, PapelPdf.Margen, y);
            var arriba = y + PiezasPdf.AltoMarca + 6;
            foreach (var (texto, estilo) in lineas)
            {
                estilo.Dibujar(lienzo, texto, PapelPdf.Margen, arriba);
                arriba += estilo.AltoLinea;
            }

            arriba += 6;
            Estilos.Titulo.Dibujar(lienzo, "Orden de servicio", PapelPdf.Margen, arriba);
            arriba += Estilos.Titulo.AltoLinea + 4;
            // La etapa y la fecha van en la misma línea: así cada copia cabe en una hoja, con las firmas.
            Estilos.Cuerpo.Dibujar(lienzo, $"Etapa: {etapa}", PapelPdf.Margen, arriba);
            Estilos.Secundario.Dibujar(lienzo, $"Ingresó el {TextosPdf.FechaHora(servicio.Fecha)}",
                PapelPdf.Margen + Estilos.Cuerpo.Medir($"Etapa: {etapa}") + 14, arriba + ((Estilos.Cuerpo.AltoLinea - Estilos.Secundario.AltoLinea) / 2));

            // El número, en rojo y alineado a la derecha, como en un talonario.
            Estilos.Secundario.Dibujar(lienzo, "N.º", derecha - Estilos.Numero.Medir(numero) - 6, y + 5, SKTextAlign.Right);
            Estilos.Numero.Dibujar(lienzo, numero, derecha, y, SKTextAlign.Right);
            Estilos.Subseccion.Dibujar(lienzo, $"Copia: {Nombre(copia)}", derecha, y + 26, SKTextAlign.Right);
            Lineas.Sello(lienzo, servicio.Entregado, derecha - 2, y + 52, 12);
        });
        maqueta.Regla(8, 12, deMarca: true);
    }

    private static void Seccion(MaquetaPdf maqueta, string titulo, DateTimeOffset? fecha = null)
    {
        maqueta.Asegurar(Estilos.Seccion.AltoLinea + (3 * Estilos.Cuerpo.AltoLinea));
        maqueta.Bloque(Estilos.Seccion.AltoLinea, (lienzo, y) =>
        {
            Estilos.Seccion.Dibujar(lienzo, titulo, PapelPdf.Margen, y);
            if (fecha is { } f)
            {
                Estilos.Secundario.Dibujar(lienzo, TextosPdf.FechaHora(f), PapelPdf.Margen + PapelPdf.AnchoUtil,
                    y + ((Estilos.Seccion.AltoLinea - Estilos.Secundario.AltoLinea) / 2), SKTextAlign.Right);
            }
        });
        maqueta.Espacio(2);
    }

    private static void ClienteYEquipo(MaquetaPdf maqueta, EquipoDto equipo)
    {
        Seccion(maqueta, "Cliente y equipo");
        // Quien firma va a todo el ancho: su nombre no se parte en media columna.
        maqueta.Fila("Cliente", equipo.EmpresaNombre, anchoEtiqueta: 104);
        maqueta.DosColumnas(
            ("Equipo", $"{TextosPdf.Nombre(equipo.Tipo)} {equipo.Marca} {equipo.Modelo}", null),
            ("Código VT", equipo.CodigoQr, Estilos.Mono),
            ("Serial", equipo.Serial, Estilos.Mono),
            ("Código interno", equipo.CodigoInterno, Estilos.Mono));
        maqueta.Espacio(6);
    }

    private static void Etapas(MaquetaPdf maqueta, ServicioDto servicio)
    {
        var porEtapa = servicio.Etapas.ToDictionary(e => e.Etapa);
        var ingreso = porEtapa[Etapa.Ingreso];
        Titulo(maqueta, ingreso);
        maqueta.Campo("Lo que busca el cliente", servicio.LoQueBuscaCliente);
        maqueta.Campo("Observación", ingreso.Observacion);

        if (porEtapa.TryGetValue(Etapa.Diagnostico, out var diagnostico))
        {
            maqueta.Espacio(4);
            Titulo(maqueta, diagnostico);
            // Sin etiqueta: el título de la etapa ya dice "Diagnóstico".
            maqueta.Campo(null, diagnostico.Diagnostico);
            maqueta.Campo("Solución propuesta", diagnostico.SolucionPropuesta);
            maqueta.Campo("Observación", diagnostico.Observacion);
        }

        if (porEtapa.TryGetValue(Etapa.Tratamiento, out var tratamiento))
        {
            maqueta.Espacio(4);
            Titulo(maqueta, tratamiento);
            maqueta.Campo("Lo que se hizo", tratamiento.LoQueSeHizo);
            maqueta.Campo("Por qué se hizo", tratamiento.Motivo);
            Cambios(maqueta, servicio.Cambios);
            maqueta.Campo("Observación", tratamiento.Observacion);
        }

        if (porEtapa.TryGetValue(Etapa.Entrega, out var entrega))
        {
            maqueta.Espacio(4);
            Titulo(maqueta, entrega);
            maqueta.Campo("Observación", entrega.Observacion ?? "Se entregó el equipo.");
        }
        else
        {
            var faltan = Enum.GetValues<Etapa>().Where(e => e > servicio.EtapaActual).Select(TextosPdf.Nombre).ToList();
            maqueta.Espacio(4);
            maqueta.Texto($"Etapas pendientes: {string.Join(" y ", faltan)}.", Estilos.Secundario);
        }

        if (servicio.Evidencias.Count > 0)
        {
            maqueta.Espacio(4);
            maqueta.Asegurar(Estilos.Etiqueta.AltoLinea + Estilos.Cuerpo.AltoLinea);
            maqueta.Texto("Evidencias (los archivos están en la app)", Estilos.Etiqueta);
            foreach (var evidencia in servicio.Evidencias)
            {
                var descripcion = string.IsNullOrWhiteSpace(evidencia.Descripcion) ? string.Empty : $": {evidencia.Descripcion.Trim()}";
                maqueta.Texto($"{TextosPdf.Nombre(evidencia.Tipo)}, {TextosPdf.Fecha(evidencia.Fecha)}{descripcion}", Estilos.Cuerpo);
            }
        }
    }

    private static void Titulo(MaquetaPdf maqueta, EtapaDto etapa)
    {
        Seccion(maqueta, TextosPdf.Nombre(etapa.Etapa), etapa.Fecha);
        if (etapa.Corregida)
        {
            maqueta.Texto(TextosPdf.EtapaCorregida, Estilos.Secundario);
        }
    }

    private static void Cambios(MaquetaPdf maqueta, IReadOnlyList<CambioDto> cambios)
    {
        if (cambios.Count == 0)
        {
            return;
        }

        maqueta.Asegurar(Estilos.Etiqueta.AltoLinea + (2 * Estilos.Cuerpo.AltoLinea));
        maqueta.Texto("Cambios de componente o de software", Estilos.Etiqueta);
        foreach (var cambio in cambios)
        {
            var clase = cambio.Clase == ClaseCambio.Hardware ? "hardware" : "software";
            // Como en la app, lo vacío no se escribe: una pieza instalada no tenía "antes".
            var detalle = new (string Nombre, string? Valor)[]
            {
                ("Antes", cambio.Antes),
                ("Después", cambio.Despues),
                ("La pieza salió de", cambio.EquipoOrigenCodigo),
                ("La pieza fue a", cambio.EquipoDestinoCodigo),
            }.Where(d => !string.IsNullOrWhiteSpace(d.Valor)).Select(d => $"{d.Nombre}: {d.Valor}");
            maqueta.Fila($"{cambio.Componente} ({clase}{(cambio.Corregido ? ", se corrigió después" : string.Empty)})", string.Join('\n', detalle), anchoEtiqueta: 170);
        }

        maqueta.Espacio(4);
    }

    /// <summary>Dos espacios de firma al final de la última página de la copia.</summary>
    private static void Firmas(MaquetaPdf maqueta) =>
        maqueta.AlFinal(AltoFirmas, (lienzo, y) =>
        {
            var ancho = (PapelPdf.AnchoUtil - 48) / 2;
            var linea = y + 40;
            foreach (var (x, texto) in new[]
            {
                (PapelPdf.Margen, "Firma y nombre del cliente"),
                (PapelPdf.Margen + ancho + 48, "Firma y nombre del técnico"),
            })
            {
                Lineas.Horizontal(lienzo, linea, x, x + ancho, 0.75f, PapelPdf.Tinta);
                Estilos.Secundario.Dibujar(lienzo, texto, x, linea + 4);
            }
        });
}
