// El aviso corto con su casilla. Lo usan el inicio de sesión y la invitación: las dos piden lo mismo.
import type { Ref } from 'react'
import { Link } from 'react-router'
import type { Privacidad } from '../api/tipos.ts'
import { Casilla } from './Controles.tsx'
import { TARJETA } from './tarjeta.ts'
import { TextoLegal } from './TextoLegal.tsx'

export const FALTA_CASILLA = 'Marca la casilla para autorizar el uso de tus datos. Sin ella no puedes seguir.'

interface Props {
  privacidad: Privacidad
  marcada: boolean
  alCambiar: (marcada: boolean) => void
  error: string | undefined
  ref?: Ref<HTMLInputElement>
}

/** La casilla nunca viene marcada: el silencio no es una autorización. */
export function Consentimiento({ privacidad, marcada, alCambiar, error, ref }: Props) {
  return (
    <div className="space-y-5">
      <section aria-labelledby="aviso-privacidad" className={`p-4 sm:p-6 ${TARJETA}`}>
        <h2 id="aviso-privacidad" className="mb-3 text-xl font-semibold">
          Aviso de privacidad
        </h2>
        <TextoLegal nivel={3}>{privacidad.aviso}</TextoLegal>
        <Link to="/privacidad" className="mt-3 inline-flex min-h-11 items-center font-semibold underline underline-offset-4">
          Leer la política completa
        </Link>
      </section>
      <Casilla ref={ref} id="acepto" marcada={marcada} alCambiar={alCambiar} error={error}>
        Leí el aviso y autorizo a {privacidad.responsable} a usar mis datos personales como dice ahí.
      </Casilla>
    </div>
  )
}
