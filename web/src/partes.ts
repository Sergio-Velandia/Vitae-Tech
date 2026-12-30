// La app se descarga por partes: al entrar, lo que usan todos; lo demás, al abrir la primera página que lo necesita.
import type { ComponentType } from 'react'

/** No se pudo descargar una parte de la app: no hay internet, o se publicó una versión nueva y la que estaba abierta ya no existe. */
export class ErrorDeDescarga extends Error {
  constructor(causa: unknown) {
    super('No se pudo descargar una parte de la aplicación.', { cause: causa })
    this.name = 'ErrorDeDescarga'
  }
}

async function descargar<M>(importar: () => Promise<M>): Promise<M> {
  try {
    return await importar()
  } catch (error) {
    throw new ErrorDeDescarga(error)
  }
}

const administracion = () => import('./paginas/administracion/modulo.ts')
const acciones = () => import('./paginas/acciones/modulo.ts')
const registrar = () => import('./paginas/acciones/RegistrarEquipo.tsx')

/** Una página de una parte, para `lazy` de una ruta. */
const pagina = <M extends Record<K, ComponentType>, K extends string>(parte: () => Promise<M>, nombre: K) => async () => ({
  Component: (await descargar(parte))[nombre] as ComponentType,
})

export const deAdministracion = (nombre: keyof Awaited<ReturnType<typeof administracion>>) => pagina(administracion, nombre)
export const deAcciones = (nombre: keyof Awaited<ReturnType<typeof acciones>>) => pagina(acciones, nombre)
export const registrarEquipo = pagina(registrar, 'PaginaRegistrarEquipo')
