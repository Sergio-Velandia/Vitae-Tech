// URL.createObjectURL no existe en jsdom: se simula y se lleva la cuenta de las URL blob: creadas y liberadas.
import { vi } from 'vitest'

export const urlsBlob = { creadas: [] as string[], liberadas: [] as string[] }

/** Se llama antes de cada prueba (configuracion.ts). */
export function simularUrlsBlob(): void {
  urlsBlob.creadas = []
  urlsBlob.liberadas = []
  let numero = 0
  URL.createObjectURL = vi.fn<typeof URL.createObjectURL>(() => {
    const url = `blob:http://localhost/${++numero}`
    urlsBlob.creadas.push(url)
    return url
  })
  URL.revokeObjectURL = vi.fn<typeof URL.revokeObjectURL>((url) => {
    urlsBlob.liberadas.push(url)
  })
}
