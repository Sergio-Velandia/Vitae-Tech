// La voz del sistema (capa C de CLAUDE.md): un recuadro azul de arranque con VT323. Solo para la carga, los estados
// vacíos y los errores del sistema (servidor caído, sin conexión, página que no existe). Nunca en fichas,
// formularios, tablas ni errores de validación: esos van en la base.
import { useId, type ReactNode } from 'react'
import { Link } from 'react-router'

interface PropsRecuadro {
  titulo: string
  children?: ReactNode
  acciones?: ReactNode
  /** h1 cuando el recuadro es toda la pantalla; h2 cuando acompaña a otra página. */
  nivel?: 1 | 2
  /** status para lo que informa (carga, vacío); alert para un error que aparece mientras la persona hace algo. */
  rol?: 'status' | 'alert'
}

export function RecuadroArranque({ titulo, children, acciones, nivel = 1, rol }: PropsRecuadro) {
  const id = useId()
  const Titulo = nivel === 1 ? 'h1' : 'h2'
  return (
    <section
      role={rol}
      aria-labelledby={id}
      className="w-full max-w-2xl bg-bios p-1.5 font-arranque text-bios-texto sm:p-2"
    >
      <div className="border-4 border-double border-bios-texto px-5 py-5 sm:px-8 sm:py-7">
        <p className="text-xl leading-none" translate="no">
          Vitae Tech
        </p>
        <Titulo id={id} tabIndex={-1} className="mt-3 text-3xl leading-tight text-bios-resaltado sm:text-4xl">
          {titulo}
        </Titulo>
        {children && <div className="mt-3 space-y-2 text-2xl leading-snug">{children}</div>}
        {acciones && <div className="mt-6 flex flex-wrap gap-3">{acciones}</div>}
      </div>
    </section>
  )
}

const CLASES_ACCION =
  'inline-flex min-h-11 items-center border-2 border-bios-texto px-4 text-2xl leading-none text-bios-texto ' +
  'hover:bg-bios-texto hover:text-bios focus-visible:bg-bios-texto focus-visible:text-bios ' +
  'focus-visible:outline-bios-resaltado'

export function BotonArranque({ children, alPulsar }: { children: ReactNode; alPulsar: () => void }) {
  return (
    <button type="button" onClick={alPulsar} className={CLASES_ACCION}>
      {children}
    </button>
  )
}

export function EnlaceArranque({ children, a }: { children: ReactNode; a: string }) {
  return (
    <Link to={a} className={CLASES_ACCION}>
      {children}
    </Link>
  )
}

/** Cursor de bloque que parpadea, como en una terminal. Solo decora: los lectores de pantalla no lo leen. */
export function CursorArranque() {
  return <span aria-hidden className="cursor-arranque ml-1 inline-block h-[0.8em] w-[0.5em] bg-bios-texto align-baseline" />
}
