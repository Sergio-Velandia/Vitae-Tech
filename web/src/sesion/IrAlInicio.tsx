import { Navigate } from 'react-router'
import { useUsuario } from './contexto.ts'
import { inicioDe } from './volver.ts'

/** La raíz lleva a cada quien a su inicio. */
export function IrAlInicio() {
  return <Navigate to={inicioDe(useUsuario().rol)} replace />
}
