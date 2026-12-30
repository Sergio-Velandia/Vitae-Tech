// Lo que se lee antes de autorizar y la casilla. Lo usan el inicio de sesión y la invitación: las dos piden lo mismo.
import { Ban, ShieldCheck, User, Wrench } from 'lucide-react'
import type { Ref } from 'react'
import type { Privacidad } from '../api/tipos.ts'
import { Casilla } from './Controles.tsx'
import { Desplegable } from './Desplegable.tsx'
import { TextoLegal } from './TextoLegal.tsx'

export const FALTA_CASILLA = 'Marca la casilla para autorizar el uso de tus datos. Sin ella no puedes seguir.'

// El resumen lo escribe la app y el texto completo llega de la API: si cambia el aviso, se revisan las dos cosas (paginas/politica.test.js).
const RESUMEN = [
  { Icono: User, titulo: 'Qué usamos', texto: 'Tu nombre, tu correo, tu empresa y lo que registras.' },
  { Icono: Wrench, titulo: 'Para qué', texto: 'Mostrarte tus equipos y documentar su servicio.' },
  { Icono: Ban, titulo: 'Qué no hacemos', texto: 'Vender tus datos ni usarlos para publicidad.' },
  { Icono: ShieldCheck, titulo: 'Tus derechos', texto: 'Verlos, corregirlos, borrarlos y retirar este permiso cuando quieras.' },
]

export function ResumenDelAviso({ privacidad }: { privacidad: Privacidad }) {
  return (
    <section aria-label="Aviso de privacidad">
      <div className="mb-4 rounded-md border border-acento/50 bg-acento/10 p-3.5">
        <p className="font-semibold">¿Por qué te lo pedimos?</p>
        <p className="mt-1">
          Así sabemos quién eres y qué equipos mostrarte. Autorizar es tu decisión, pero sin esos datos no podemos abrirte la cuenta.
        </p>
      </div>
      <ul className="divide-y divide-borde/40">
        {RESUMEN.map(({ Icono, titulo, texto }) => (
          <li key={titulo} className="flex gap-3.5 py-3 first:pt-0">
            <Icono aria-hidden className="mt-0.5 size-5 shrink-0 text-acento" />
            <div>
              <p className="font-semibold">{titulo}</p>
              <p className="text-secundario">{texto}</p>
            </div>
          </li>
        ))}
      </ul>
      <div className="border-t border-borde/40 pt-1">
        <Desplegable titulo="Leer el aviso completo">
          <TextoLegal nivel={2}>{privacidad.aviso}</TextoLegal>
          <a
            href="/privacidad"
            target="_blank"
            rel="noopener"
            className="mt-3 inline-flex min-h-11 items-center font-semibold underline underline-offset-4"
          >
            Leer la política completa (se abre en otra pestaña)
          </a>
        </Desplegable>
      </div>
    </section>
  )
}

interface Props {
  privacidad: Privacidad
  marcada: boolean
  alCambiar: (marcada: boolean) => void
  error: string | undefined
  ref?: Ref<HTMLInputElement>
}

/** La casilla nunca viene marcada: el silencio no es una autorización. */
export function CasillaDeAutorizacion({ privacidad, marcada, alCambiar, error, ref }: Props) {
  return (
    <Casilla ref={ref} id="acepto" marcada={marcada} alCambiar={alCambiar} error={error}>
      Leí el aviso y autorizo a {privacidad.responsable} a usar mis datos como dice ahí.
    </Casilla>
  )
}
