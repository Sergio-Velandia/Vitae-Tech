import { Navigate, Outlet, useLocation } from 'react-router'
import { PantallaCarga, PantallaErrorSistema, PantallaEspera, PantallaSinConexion } from '../arranque/Pantallas.tsx'
import { useSesion } from './contexto.ts'
import { rutaEntrar } from './volver.ts'

/** Las rutas de adentro piden sesión. Sin ella, manda a iniciar sesión y, al entrar, devuelve a donde se iba. */
export function RutaProtegida() {
  const { estado, reintentar } = useSesion()
  const { pathname, search } = useLocation()

  switch (estado.tipo) {
    case 'comprobando':
      return <PantallaCarga />
    case 'sin-conexion':
      return <PantallaSinConexion alReintentar={reintentar} />
    case 'espera':
      return <PantallaEspera segundos={estado.segundos} alReintentar={reintentar} />
    case 'error-sistema':
      return <PantallaErrorSistema alReintentar={reintentar} />
    case 'anonima':
      return <Navigate to={estado.salio ? '/entrar' : rutaEntrar(`${pathname}${search}`, estado.terminada)} replace />
    case 'activa':
      return <Outlet />
  }
}
