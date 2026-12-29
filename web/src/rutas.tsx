import { Navigate, type RouteObject } from 'react-router'
import { PaginaEntrarDemo } from './demo/EntrarDemo.tsx'
import { ES_DEMO } from './demo/modo.ts'
import { SoloFueraDeLaDemo } from './demo/SoloFueraDeLaDemo.tsx'
import { ErrorDeRuta, PantallaNoEncontrada } from './arranque/Pantallas.tsx'
import { Columna, MarcoApp, MarcoPublico } from './componentes/Marcos.tsx'
import { PaginaEntrar } from './paginas/Entrar.tsx'
import { PaginaEquipos } from './paginas/Equipos.tsx'
import { PaginaFichaEquipo } from './paginas/FichaEquipo.tsx'
import { PaginaInvitacion } from './paginas/Invitacion.tsx'
import { PaginaPanel } from './paginas/Panel.tsx'
import { PaginaPrivacidad } from './paginas/Privacidad.tsx'
import {
  PaginaAbrirServicio,
  PaginaConfirmarEquipo,
  PaginaDarDeBaja,
  PaginaRechazarEquipo,
} from './paginas/acciones/AccionesDeUnTexto.tsx'
import {
  PaginaAjustarYConfirmar,
  PaginaCorregirCambio,
  PaginaCorregirEquipo,
  PaginaCorregirEtapa,
} from './paginas/acciones/Correcciones.tsx'
import { PaginaParteInterna } from './paginas/acciones/ParteInterna.tsx'
import { SoloAdministrador } from './paginas/administracion/comun.tsx'
import { PaginaBorrado } from './paginas/administracion/borrados/DetalleBorrado.tsx'
import { PaginaBorrados } from './paginas/administracion/borrados/ListaDeBorrados.tsx'
import { PaginaNuevoBorrado } from './paginas/administracion/borrados/NuevoBorrado.tsx'
import { PaginaDesactivarEmpresa, PaginaEmpresa, PaginaEmpresas, PaginaNuevaEmpresa } from './paginas/administracion/Empresas.tsx'
import { PaginaDesactivarUsuario } from './paginas/administracion/usuarios/DesactivarUsuario.tsx'
import { PaginaUsuario } from './paginas/administracion/usuarios/DetalleUsuario.tsx'
import { PaginaUsuarios } from './paginas/administracion/usuarios/ListaDeUsuarios.tsx'
import { PaginaNuevoUsuario } from './paginas/administracion/usuarios/NuevoUsuario.tsx'
import { PaginaRegistrarEquipo } from './paginas/acciones/RegistrarEquipo.tsx'
import { PaginaRegistrarEtapa } from './paginas/acciones/RegistrarEtapa.tsx'
import { PaginaSubirEvidencia, PaginaSubirFoto } from './paginas/acciones/SubirArchivos.tsx'
import { PaginaTrasladar } from './paginas/acciones/Trasladar.tsx'
import { IrAlInicio } from './sesion/IrAlInicio.tsx'
import { RutaProtegida } from './sesion/RutaProtegida.tsx'
import { SoloSinSesion } from './sesion/SoloSinSesion.tsx'

export const rutas: RouteObject[] = [
  {
    errorElement: <ErrorDeRuta />,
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
                  { path: 'equipos/nuevo', element: <PaginaRegistrarEquipo /> },
                  // Acciones sobre un equipo: cada una en su página, para que funcionen igual en el celular.
                  { path: 'equipos/:codigo/confirmar', element: <PaginaConfirmarEquipo /> },
                  { path: 'equipos/:codigo/confirmar/ajustar', element: <PaginaAjustarYConfirmar /> },
                  { path: 'equipos/:codigo/corregir', element: <PaginaCorregirEquipo /> },
                  { path: 'equipos/:codigo/servicios/:servicioId/etapas/:etapa/corregir', element: <PaginaCorregirEtapa /> },
                  { path: 'equipos/:codigo/cambios/:cambioId/corregir', element: <PaginaCorregirCambio /> },
                  { path: 'equipos/:codigo/rechazar', element: <PaginaRechazarEquipo /> },
                  { path: 'equipos/:codigo/baja', element: <PaginaDarDeBaja /> },
                  { path: 'equipos/:codigo/trasladar', element: <PaginaTrasladar /> },
                  { path: 'equipos/:codigo/servicio', element: <PaginaAbrirServicio /> },
                  { path: 'equipos/:codigo/servicio/etapa', element: <PaginaRegistrarEtapa /> },
                  { path: 'equipos/:codigo/eventos/:eventoId/interno', element: <PaginaParteInterna /> },
                  {
                    element: <SoloFueraDeLaDemo />,
                    children: [
                      { path: 'equipos/:codigo/foto', element: <PaginaSubirFoto /> },
                      { path: 'equipos/:codigo/servicios/:servicioId/evidencia', element: <PaginaSubirEvidencia /> },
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
                  { path: 'empresas', element: <PaginaEmpresas /> },
                  { path: 'usuarios', element: <PaginaUsuarios /> },
                  { path: 'borrados', element: <PaginaBorrados /> },
                  {
                    element: <Columna />,
                    children: [
                      { path: 'empresas/:empresaId', element: <PaginaEmpresa /> },
                      { path: 'usuarios/:usuarioId', element: <PaginaUsuario /> },
                      { path: 'borrados/:solicitudId', element: <PaginaBorrado /> },
                      {
                        element: <SoloFueraDeLaDemo />,
                        children: [
                          { path: 'empresas/nueva', element: <PaginaNuevaEmpresa /> },
                          { path: 'empresas/:empresaId/desactivar', element: <PaginaDesactivarEmpresa /> },
                          { path: 'usuarios/nuevo', element: <PaginaNuevoUsuario /> },
                          { path: 'usuarios/:usuarioId/desactivar', element: <PaginaDesactivarUsuario /> },
                          { path: 'borrados/nueva', element: <PaginaNuevoBorrado /> },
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
