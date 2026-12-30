import { Link } from 'react-router'
import type { Autorizacion } from '../../../api/tipos.ts'
import { fechaHora } from '../../../utilidades/formato.ts'

const COMO: Record<Autorizacion['medio'], string> = {
  invitacion: 'La persona la dio al crear su contraseña.',
  al_entrar: 'La persona la dio al iniciar sesión.',
  declarada_por_tecnico: 'La declaraste al crear la cuenta, para usar su nombre y su correo.',
}

/** La prueba de que autorizó, por si la pide la persona o la SIC. No se puede cambiar ni borrar. */
export function AutorizacionDeDatos({ autorizaciones, borrada = false }: { autorizaciones: Autorizacion[]; borrada?: boolean }) {
  const propia = autorizaciones.some((a) => a.medio !== 'declarada_por_tecnico')
  return (
    <>
      {!propia && (
        <p>
          {borrada
            ? 'Nunca llegó a autorizar el uso de sus datos en la aplicación.'
            : 'Todavía no ha autorizado el uso de sus datos. La aplicación se lo pide al entrar, y hasta entonces no ve ningún equipo.'}
        </p>
      )}
      {autorizaciones.length > 0 && (
        <ul className={`grid gap-3 ${propia ? '' : 'mt-3'}`}>
          {autorizaciones.map((a) => (
            <li key={`${a.versionAviso} ${a.medio}`}>
              <span className="block font-semibold">{fechaHora(a.fecha)}</span>
              <span className="block text-secundario">{COMO[a.medio]}</span>
              <Link to={`/privacidad?version=${a.versionAviso}`} className="inline-flex min-h-11 items-center underline underline-offset-4">
                Leer la versión {a.versionAviso} del aviso
              </Link>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}
