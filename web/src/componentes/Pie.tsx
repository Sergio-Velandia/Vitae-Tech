import { version } from '../../package.json'
import { Link, useLocation } from 'react-router'
import { NombreMarca } from './NombreMarca.tsx'

/** La barra gris del final de cada página, como la de estado del banner. A la derecha, el enlace de privacidad, en Instrument
 *  Sans: lo ve también quien no tiene cuenta. */
export function Pie() {
  const { pathname } = useLocation()
  return (
    <footer className="barra-gris bg-panel pb-[env(safe-area-inset-bottom)] text-texto">
      <div className="mx-auto flex min-h-9 max-w-6xl flex-wrap items-center justify-between gap-x-6 px-4 sm:px-6">
        <NombreMarca version={version} />
        <Link
          to="/privacidad"
          aria-current={pathname === '/privacidad' ? 'page' : undefined}
          className="inline-flex min-h-11 items-center text-sm underline underline-offset-4 aria-[current=page]:font-semibold"
        >
          Privacidad
        </Link>
      </div>
    </footer>
  )
}
