import type { ReactNode } from 'react'
import { version } from '../../package.json'
import { Link, useLocation } from 'react-router'
import { NombreMarca } from './NombreMarca.tsx'
import { BORRAR_MIS_DATOS } from './ComoPedirBorrado.tsx'

const BARRA = 'barra-gris bg-panel pb-[env(safe-area-inset-bottom)] text-texto'

/** El pie delgado, dentro de la aplicación: la barra gris de estado del banner. A la derecha, el enlace de privacidad, en
 *  Instrument Sans. */
export function Pie() {
  return (
    <footer className={BARRA}>
      <div className="mx-auto flex min-h-9 max-w-6xl flex-wrap items-center justify-between gap-x-6 px-4 sm:px-6">
        <NombreMarca version={version} />
        <Link to="/privacidad" className="inline-flex min-h-11 items-center text-sm underline underline-offset-4">
          Privacidad
        </Link>
      </div>
    </footer>
  )
}

function Grupo({ titulo, children }: { titulo: string; children: ReactNode }) {
  return (
    <nav aria-label={titulo}>
      <p aria-hidden className="font-semibold">
        {titulo}
      </p>
      <ul className="mt-1">{children}</ul>
    </nav>
  )
}

function Enlace({ a, actual = false, children }: { a: string; actual?: boolean; children: string }) {
  return (
    <li>
      <Link
        to={a}
        aria-current={actual ? 'page' : undefined}
        className="inline-flex min-h-11 items-center underline-offset-4 hover:underline aria-[current=page]:font-semibold"
      >
        {children}
      </Link>
    </li>
  )
}

/** El pie de las páginas públicas: lo ve también quien no tiene cuenta, y desde aquí llega a todo lo que puede abrir. */
export function PieCompleto() {
  const { pathname } = useLocation()
  return (
    <footer className={BARRA}>
      <div className="mx-auto max-w-6xl px-4 pt-8 pb-4 sm:px-6">
        <div className="flex flex-wrap justify-between gap-x-16 gap-y-6">
          <div>
            <NombreMarca />
            <p className="mt-1">La hoja de vida de cada equipo.</p>
          </div>
          <div className="flex flex-wrap gap-x-16 gap-y-6">
            <Grupo titulo="Aplicación">
              <Enlace a="/entrar" actual={pathname === '/entrar'}>
                Iniciar sesión
              </Enlace>
              <Enlace a="/equipos">Equipos</Enlace>
            </Grupo>
            <Grupo titulo="Legal">
              <Enlace a="/privacidad" actual={pathname === '/privacidad'}>
                Privacidad
              </Enlace>
              <Enlace a={`/privacidad#${BORRAR_MIS_DATOS}`}>Borrar mis datos</Enlace>
            </Grupo>
          </div>
        </div>
        <p className="mt-6 border-t border-borde pt-4 text-sm">v{version}</p>
      </div>
    </footer>
  )
}
