// Lo que comparten los eventos de una línea de vida.
import { createContext, use } from 'react'
import { rutaFicha } from '../../api/equipos.ts'
import type { Equipo, ParteInterna } from '../../api/tipos.ts'

export interface Linea {
  equipo: Equipo
  esAdmin: boolean
  /** Solo en la sesión del técnico: la parte interna vigente de cada evento. null mientras carga o si falló. */
  partes: Map<string, ParteInterna> | null
}

export const ContextoLinea = createContext<Linea | null>(null)
export const useLinea = () => use(ContextoLinea)!

/** El técnico corrige lo registrado en un equipo activo o de baja; un pendiente se ajusta al confirmarlo. */
export function useCorregible() {
  const { equipo, esAdmin } = useLinea()
  return esAdmin && (equipo.estado === 'activo' || equipo.estado === 'de_baja') ? rutaFicha(equipo) : null
}
