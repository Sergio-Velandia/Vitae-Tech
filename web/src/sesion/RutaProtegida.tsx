import { Navigate, Outlet, useLocation } from 'react-router'
import { PantallaCarga, PantallaErrorSistema, PantallaEspera, PantallaSinConexion } from '../arranque/Pantallas.tsx'
import { MarcoAutorizacion } from '../componentes/Marcos.tsx'
import { PaginaAutorizar } from '../paginas/Autorizar.tsx'
import { ES_DEMO } from '../demo/modo.ts'
import { useSesion } from './contexto.ts'
import { INICIO, rutaEntrar } from './volver.ts'

/**
 * Las rutas de adentro piden sesión. Sin ella, manda a iniciar sesión y, al entrar, devuelve a donde se iba. Si le falta autorizar el
 * uso de sus datos, en esa misma dirección muestra el aviso.
 */
export function RutaProtegida() {
  const { estado, reintentar } = useSesion()
  const { pathname, search } = useLocation()
  // La demo se reinició: el equipo que se estaba viendo puede ya no existir.
  const desde = ES_DEMO && estado.tipo === 'anonima' && estado.terminada ? INICIO : `${pathname}${search}`

  switch (estado.tipo) {
    case 'comprobando':
      return <PantallaCarga texto="Comprobando la sesión" />
    case 'sin-conexion':
      return <PantallaSinConexion alReintentar={reintentar} />
    case 'espera':
      return <PantallaEspera segundos={estado.segundos} alReintentar={reintentar} />
    case 'error-sistema':
      return <PantallaErrorSistema alReintentar={reintentar} />
    case 'anonima':
      return <Navigate to={estado.salio ? '/entrar' : rutaEntrar(desde, estado.terminada)} replace />
    case 'activa':
      return estado.usuario.autorizacionPendiente ? (
        <MarcoAutorizacion>
          <PaginaAutorizar />
        </MarcoAutorizacion>
      ) : (
        <Outlet />
      )
  }
}
