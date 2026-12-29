import type { Privacidad } from '../api/tipos.ts'

/** El ancla de esta sección en /privacidad: la usan el pie y la tarjeta «¿Quieres borrar tus datos?». */
export const BORRAR_MIS_DATOS = 'borrar-mis-datos'

const ASUNTO = 'Borrar mis datos personales de Vitae Tech'
const MENSAJE = `Pido que se borren mis datos personales de Vitae Tech.

Mi nombre:
El correo de mi cuenta, si tengo una:
La empresa o el equipo donde aparecen mis datos:
`

/** A quién escribir, qué decir y cuánto tarda. Sirve también para quien no tiene cuenta o no quiso autorizar. El teléfono solo
 *  sale si el técnico decidió publicarlo. */
export function ComoPedirBorrado({ privacidad }: { privacidad: Pick<Privacidad, 'correo' | 'telefono'> }) {
  const { correo, telefono } = privacidad
  return (
    <section aria-labelledby={BORRAR_MIS_DATOS}>
      <h2 id={BORRAR_MIS_DATOS} tabIndex={-1} className="text-xl font-semibold outline-none">
        Cómo pedir que se borren tus datos
      </h2>
      <div className="mt-3 space-y-3">
        <p>
          Escribe a <span className="font-semibold break-all">{correo}</span>
          {telefono && (
            <>
              {' '}
              o llama al <span className="font-semibold whitespace-nowrap">{telefono}</span>
            </>
          )}
          . No necesitas tener cuenta. Di:
        </p>
        <ul className="list-disc space-y-1.5 pl-5">
          <li>que pides borrar tus datos personales de Vitae Tech;</li>
          <li>tu nombre y, si tienes cuenta, el correo con el que entras;</li>
          <li>la empresa o el equipo donde aparecen tus datos, si lo sabes.</li>
        </ul>
        <p>La respuesta llega en máximo 15 días hábiles, contados desde el día siguiente a recibir tu mensaje.</p>
        <a
          href={`mailto:${correo}?subject=${encodeURIComponent(ASUNTO)}&body=${encodeURIComponent(MENSAJE)}`}
          className="inline-flex min-h-11 items-center font-semibold underline underline-offset-4"
        >
          Escribir el correo
        </a>
      </div>
    </section>
  )
}
