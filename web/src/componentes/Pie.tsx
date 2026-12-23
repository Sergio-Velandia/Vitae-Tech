import { version } from '../../package.json'
import { NombreMarca } from './NombreMarca.tsx'

/** La barra gris del final de cada página, como la de estado del banner. A la derecha irá el enlace de privacidad (Fase 5),
 *  en Instrument Sans. */
export function Pie() {
  return (
    <footer className="barra-gris bg-panel pb-[env(safe-area-inset-bottom)] text-texto">
      <div className="mx-auto flex min-h-9 max-w-6xl flex-wrap items-center justify-between gap-x-6 px-4 sm:px-6">
        <NombreMarca version={version} />
      </div>
    </footer>
  )
}
