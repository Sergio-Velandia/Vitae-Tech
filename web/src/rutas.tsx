import { Navigate, type RouteObject } from 'react-router'
import { PaginaEntrarDemo } from './demo/EntrarDemo.tsx'
import { ES_DEMO } from './demo/modo.ts'
import { SoloFueraDeLaDemo } from './demo/SoloFueraDeLaDemo.tsx'
import { ErrorDeRuta, PantallaCarga, PantallaNoEncontrada } from './arranque/Pantallas.tsx'
import { Columna, MarcoApp, MarcoPublico } from './componentes/Marcos.tsx'
import { PaginaEntrar } from './paginas/Entrar.tsx'
import { PaginaEquipos } from './paginas/Equipos.tsx'
import { PaginaFichaEquipo } from './paginas/FichaEquipo.tsx'
import { PaginaInvitacion } from './paginas/Invitacion.tsx'
import { PaginaPanel } from './paginas/Panel.tsx'
import { PaginaPrivacidad } from './paginas/Privacidad.tsx'
import { SoloAdministrador } from './paginas/administracion/comun.tsx'
import { deAcciones, deAdministracion, registrarEquipo } from './partes.ts'
import { IrAlInicio } from './sesion/IrAlInicio.tsx'
import { RutaProtegida } from './sesion/RutaProtegida.tsx'
import { SoloSinSesion } from './sesion/SoloSinSesion.tsx'

export const rutas: RouteObject[] = [
  {
    errorElement: <ErrorDeRuta />,
    // Mientras se descarga la parte de la primera página que se abre.
    HydrateFallback: PantallaCarga,
    children: [
      {
        element: <SoloSinSesion />,
        children: [{ element: <MarcoPublico />, children: [{ path: 'entrar', element: ES_DEMO ? <PaginaEntrarDemo /> : <PaginaEntrar /> }] }],
      },
      {
        // La invitación y la privacidad no esperan a comprobar la sesión: no la necesitan.
        element: <MarcoPublico />,
        children: [{ path: 'invitacion', element: <PaginaInvitacion /> }, { path: 'privacidad', element: <PaginaPrivacidad /> }],
      },
      {
        element: <RutaProtegida />,
        children: [
          {
            element: <MarcoApp />,
            children: [
              { index: true, element: <IrAlInicio /> },
              { path: 'equipos', element: <PaginaEquipos /> },
              {
                // El inicio del técnico y su cola: los equipos que registró un cliente y esperan su revisión.
                element: <SoloAdministrador />,
                children: [
                  { path: 'panel', element: <PaginaPanel /> },
                  { path: 'revision', element: <PaginaEquipos porRevisar /> },
                ],
              },
              // La ruta que abre el QR de la etiqueta de activo: {App:UrlFrontend}/equipos/{código}.
              { path: 'equipos/:codigo', element: <PaginaFichaEquipo /> },
              {
                element: <Columna />,
                children: [
                  { path: 'equipos/nuevo', lazy: registrarEquipo },
                  // Acciones sobre un equipo: cada una en su página, para que funcionen igual en el celular.
                  { path: 'equipos/:codigo/confirmar', lazy: deAcciones('PaginaConfirmarEquipo') },
                  { path: 'equipos/:codigo/confirmar/ajustar', lazy: deAcciones('PaginaAjustarYConfirmar') },
                  { path: 'equipos/:codigo/corregir', lazy: deAcciones('PaginaCorregirEquipo') },
                  { path: 'equipos/:codigo/servicios/:servicioId/etapas/:etapa/corregir', lazy: deAcciones('PaginaCorregirEtapa') },
                  { path: 'equipos/:codigo/cambios/:cambioId/corregir', lazy: deAcciones('PaginaCorregirCambio') },
                  { path: 'equipos/:codigo/rechazar', lazy: deAcciones('PaginaRechazarEquipo') },
                  { path: 'equipos/:codigo/baja', lazy: deAcciones('PaginaDarDeBaja') },
                  { path: 'equipos/:codigo/trasladar', lazy: deAcciones('PaginaTrasladar') },
                  { path: 'equipos/:codigo/servicio', lazy: deAcciones('PaginaAbrirServicio') },
                  { path: 'equipos/:codigo/servicio/etapa', lazy: deAcciones('PaginaRegistrarEtapa') },
                  { path: 'equipos/:codigo/eventos/:eventoId/interno', lazy: deAcciones('PaginaParteInterna') },
                  {
                    element: <SoloFueraDeLaDemo />,
                    children: [
                      { path: 'equipos/:codigo/foto', lazy: deAcciones('PaginaSubirFoto') },
                      { path: 'equipos/:codigo/servicios/:servicioId/evidencia', lazy: deAcciones('PaginaSubirEvidencia') },
                    ],
                  },
                ],
              },
              {
                // Solo el técnico: para el cliente estas páginas no existen y no piden nada a la API.
                path: 'administracion',
                element: <SoloAdministrador />,
                children: [
                  { index: true, element: <Navigate to="empresas" replace /> },
                  { path: 'empresas', lazy: deAdministracion('PaginaEmpresas') },
                  { path: 'usuarios', lazy: deAdministracion('PaginaUsuarios') },
                  { path: 'borrados', lazy: deAdministracion('PaginaBorrados') },
                  {
                    element: <Columna />,
                    children: [
                      { path: 'empresas/:empresaId', lazy: deAdministracion('PaginaEmpresa') },
                      { path: 'usuarios/:usuarioId', lazy: deAdministracion('PaginaUsuario') },
                      { path: 'borrados/:solicitudId', lazy: deAdministracion('PaginaBorrado') },
                      {
                        element: <SoloFueraDeLaDemo />,
                        children: [
                          { path: 'empresas/nueva', lazy: deAdministracion('PaginaNuevaEmpresa') },
                          { path: 'empresas/:empresaId/desactivar', lazy: deAdministracion('PaginaDesactivarEmpresa') },
                          { path: 'usuarios/nuevo', lazy: deAdministracion('PaginaNuevoUsuario') },
                          { path: 'usuarios/:usuarioId/desactivar', lazy: deAdministracion('PaginaDesactivarUsuario') },
                          { path: 'borrados/nueva', lazy: deAdministracion('PaginaNuevoBorrado') },
                        ],
                      },
                    ],
                  },
                ],
              },
            ],
          },
        ],
      },
      { path: '*', element: <PantallaNoEncontrada /> },
    ],
  },
]
