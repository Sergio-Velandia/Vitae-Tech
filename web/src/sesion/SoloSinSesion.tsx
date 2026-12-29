import { Navigate, Outlet, useSearchParams } from 'react-router'
import { PantallaCarga, PantallaErrorSistema, PantallaEspera, PantallaSinConexion } from '../arranque/Pantallas.tsx'
import { useSesion } from './contexto.ts'
import { destinoSeguro } from './volver.ts'

/**
 * Iniciar sesión solo tiene sentido sin sesión. Mientras se comprueba la cookie muestra la carga; si ya hay sesión (por
 * ejemplo, al escanear el QR con la sesión abierta) va directo al destino de ?volver=.
 */
export function SoloSinSesion() {
  const { estado, reintentar } = useSesion()
  const [parametros] = useSearchParams()

  switch (estado.tipo) {
    case 'comprobando':
      return <PantallaCarga texto="Comprobando la sesión" />
    case 'sin-conexion':
      return <PantallaSinConexion alReintentar={reintentar} />
    case 'espera':
      return <PantallaEspera segundos={estado.segundos} alReintentar={reintentar} />
    case 'error-sistema':
      return <PantallaErrorSistema alReintentar={reintentar} />
    case 'activa':
      return <Navigate to={destinoSeguro(parametros.get('volver'))} replace />
    case 'anonima':
      return <Outlet />
  }
}
