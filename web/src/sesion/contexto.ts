import { createContext, useContext } from 'react'
import type { Usuario } from '../api/tipos.ts'

export type EstadoSesion =
  | { tipo: 'comprobando' }
  /**
   * terminada: la sesión venció o se revocó. salio: la persona la cerró con "Cerrar sesión", así que no se le ofrece
   * volver a donde estaba (puede entrar otra persona).
   */
  | { tipo: 'anonima'; terminada: boolean; salio?: boolean }
  | { tipo: 'activa'; usuario: Usuario }
  | { tipo: 'sin-conexion' }
  /** La API pidió esperar (429). */
  | { tipo: 'espera'; segundos: number | undefined }
  | { tipo: 'error-sistema' }

export interface ContextoSesion {
  estado: EstadoSesion
  /** Inicia sesión. Los errores (credenciales, límite, conexión) los maneja el formulario. */
  entrar: (correo: string, contrasena: string) => Promise<void>
  /** Cierra la sesión en la API. Si falla, la sesión sigue abierta y el error sube a quien llamó. */
  salir: () => Promise<void>
  /** Vuelve a pedir quién es la persona, después de autorizar el uso de sus datos. */
  recargarUsuario: () => Promise<void>
  /** Vuelve a comprobar la sesión después de un fallo de conexión o del servidor. */
  reintentar: () => void
}

export const Contexto = createContext<ContextoSesion | null>(null)

export function useSesion(): ContextoSesion {
  const contexto = useContext(Contexto)
  if (!contexto) throw new Error('useSesion necesita un ProveedorSesion más arriba.')
  return contexto
}

/** El usuario de una sesión activa. Solo para pantallas que están detrás de RutaProtegida. */
export function useUsuario(): Usuario {
  const { estado } = useSesion()
  if (estado.tipo !== 'activa') throw new Error('useUsuario solo funciona con una sesión activa.')
  return estado.usuario
}
