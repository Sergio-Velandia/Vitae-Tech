import './estilos.css'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { createBrowserRouter } from 'react-router'
import { RouterProvider } from 'react-router/dom'
import { AvisoDemo } from './demo/AvisoDemo.tsx'
import { ES_DEMO } from './demo/modo.ts'
import { rutas } from './rutas.tsx'
import { ProveedorSesion } from './sesion/Sesion.tsx'

const raiz = document.getElementById('raiz')
if (!raiz) throw new Error('Falta el elemento #raiz en index.html.')

// La letra del recuadro de arranque se pide desde el principio: cuando hace falta (la API caída, sin red) puede que ya no
// haya a quién pedírsela.
void document.fonts.load('1rem VT323').catch(() => {})

const enrutador = createBrowserRouter(rutas)

createRoot(raiz).render(
  <StrictMode>
    <ProveedorSesion>
      {ES_DEMO && <AvisoDemo />}
      <RouterProvider router={enrutador} />
    </ProveedorSesion>
  </StrictMode>,
)
