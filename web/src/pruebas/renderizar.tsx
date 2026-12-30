import { render } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { AvisoDemo } from '../demo/AvisoDemo.tsx'
import { ES_DEMO } from '../demo/modo.ts'
import { PAUSA_ENTRE_PASOS_MS } from '../componentes/FormularioPorPasos.tsx'
import { rutas } from '../rutas.tsx'
import { ProveedorSesion } from '../sesion/Sesion.tsx'

/** La aplicación completa (rutas y sesión) empezando en `ruta`, con el enrutador a mano para revisar la dirección. */
export function renderizarApp(ruta: string) {
  const enrutador = createMemoryRouter(rutas, { initialEntries: [ruta] })
  const usuario = userEvent.setup()
  render(
    <ProveedorSesion>
      {ES_DEMO && <AvisoDemo />}
      <RouterProvider router={enrutador} />
    </ProveedorSesion>,
  )
  const direccion = () => {
    const { pathname, search, hash } = enrutador.state.location
    return `${pathname}${search}${hash}`
  }
  return { enrutador, usuario, direccion }
}

/** Lo que tarda una persona en mirar el paso nuevo: antes de eso, los botones no responden (toque doble). */
export const mirarElPaso = () => new Promise((listo) => setTimeout(listo, PAUSA_ENTRE_PASOS_MS + 10))
