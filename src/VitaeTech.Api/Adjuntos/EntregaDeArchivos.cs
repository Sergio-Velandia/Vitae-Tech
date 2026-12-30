using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Adjuntos;

internal static class EntregaDeArchivos
{
    /// <summary>
    /// Entrega un archivo guardado con cabeceras que impiden que el navegador lo interprete como otra cosa: el tipo
    /// guardado con nosniff, una CSP que no deja ejecutar nada, sin caché compartida y con el nombre que pone la API.
    /// </summary>
    public static FileContentResult Entregar(this ControllerBase controlador, ArchivoParaEntregar archivo, string nombre)
    {
        var (extension, enLinea) = archivo.TipoContenido switch
        {
            Adjunto.Jpeg => ("jpg", true),
            Adjunto.Png => ("png", true),
            Adjunto.Pdf => ("pdf", false),
            _ => ("txt", false),
        };
        controlador.Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        controlador.Response.Headers[HeaderNames.ContentSecurityPolicy] = "default-src 'none'; sandbox";
        controlador.Response.Headers[HeaderNames.CacheControl] = "private, no-store";
        var tipo = archivo.TipoContenido == Adjunto.Texto ? "text/plain; charset=utf-8" : archivo.TipoContenido;
        if (!enLinea)
        {
            return controlador.File(archivo.Contenido, tipo, $"{nombre}.{extension}");
        }

        controlador.Response.Headers[HeaderNames.ContentDisposition] = new ContentDisposition { Inline = true, FileName = $"{nombre}.{extension}" }.ToString();
        return controlador.File(archivo.Contenido, tipo);
    }
}
