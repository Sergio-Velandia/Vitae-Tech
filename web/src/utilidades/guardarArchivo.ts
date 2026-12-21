import type { Archivo } from '../api/cliente.ts'

/** Entrega al navegador un archivo ya descargado con el token, con el nombre que le puso la API. */
export function guardarArchivo({ contenido, nombre }: Archivo, nombrePorDefecto: string): void {
  const url = URL.createObjectURL(contenido)
  const enlace = document.createElement('a')
  enlace.href = url
  enlace.download = nombre ?? nombrePorDefecto
  enlace.hidden = true
  document.body.append(enlace)
  enlace.click()
  enlace.remove()
  // Algunos navegadores leen la URL después del clic: se libera un momento después.
  setTimeout(() => URL.revokeObjectURL(url), 60_000)
}

/**
 * Abre un PDF descargado con el token en una pestaña nueva, para imprimirlo. La pestaña se abre antes de pedir el
 * archivo (dentro del clic) para que el navegador no la bloquee. Si no hay visor de PDF (Chrome en Android) o la
 * pestaña no se pudo abrir, el archivo se descarga.
 */
export async function abrirArchivo(obtener: () => Promise<Archivo>, nombrePorDefecto: string): Promise<void> {
  const conVisor = navigator.pdfViewerEnabled !== false
  const ventana = conVisor ? window.open('', '_blank') : null
  let archivo: Archivo
  try {
    archivo = await obtener()
  } catch (error) {
    ventana?.close()
    throw error
  }
  if (!ventana || ventana.closed) {
    guardarArchivo(archivo, nombrePorDefecto)
    return
  }
  const url = URL.createObjectURL(archivo.contenido)
  ventana.location.href = url
  setTimeout(() => URL.revokeObjectURL(url), 60_000)
}
