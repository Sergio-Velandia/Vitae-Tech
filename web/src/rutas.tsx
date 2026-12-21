import { Navigate, type RouteObject } from 'react-router'
import { ErrorDeRuta, PantallaNoEncontrada } from './arranque/Pantallas.tsx'
import { MarcoApp, MarcoPublico } from './componentes/Marcos.tsx'
import { PaginaEntrar } from './paginas/Entrar.tsx'
import { PaginaEquipos } from './paginas/Equipos.tsx'
import { PaginaFichaEquipo } from './paginas/FichaEquipo.tsx'
import { PaginaInvitacion } from './paginas/Invitacion.tsx'
import { RutaProtegida } from './sesion/RutaProtegida.tsx'
import { SoloSinSesion } from './sesion/SoloSinSesion.tsx'
import { INICIO } from './sesion/volver.ts'

export const rutas: RouteObject[] = [
  {
    errorElement: <ErrorDeRuta />,
    children: [
      {
        element: <SoloSinSesion />,
        children: [{ element: <MarcoPublico />, children: [{ path: 'entrar', element: <PaginaEntrar /> }] }],
      },
      {
        // La invitación no espera a comprobar la sesión: no la necesita.
        element: <MarcoPublico />,
        children: [{ path: 'invitacion', element: <PaginaInvitacion /> }],
      },
      {
        element: <RutaProtegida />,
        children: [
          {
            element: <MarcoApp />,
            children: [
              { index: true, element: <Navigate to={INICIO} replace /> },
              { path: 'equipos', element: <PaginaEquipos /> },
              // La ruta que abre el QR de la etiqueta de activo: {App:UrlFrontend}/equipos/{código}.
              { path: 'equipos/:codigo', element: <PaginaFichaEquipo /> },
            ],
          },
        ],
      },
      { path: '*', element: <PantallaNoEncontrada /> },
    ],
  },
]
