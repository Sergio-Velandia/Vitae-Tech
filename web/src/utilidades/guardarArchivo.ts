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
