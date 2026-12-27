// El enlace de invitación se muestra una sola vez y vive solo en la memoria de esta página: nunca en el borrador ni en el
// almacenamiento.
import { Copy } from 'lucide-react'
import { useState } from 'react'
import { generarInvitacion } from '../../../api/administracion.ts'
import type { Invitacion, UsuarioAdministrado } from '../../../api/tipos.ts'
import { Aviso } from '../../../componentes/Aviso.tsx'
import { Boton } from '../../../componentes/Boton.tsx'
import { CLASES_INPUT } from '../../../componentes/Campo.tsx'
import { fechaHora } from '../../../utilidades/formato.ts'
import { mensajeDeFallo } from './comun.ts'

export function Invitar({ usuario, impedimento }: { usuario: UsuarioAdministrado; impedimento: string | null }) {
  const [invitacion, setInvitacion] = useState<Invitacion | null>(null)
  const [generando, setGenerando] = useState(false)
  const [copiado, setCopiado] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function generar() {
    setGenerando(true)
    setError(null)
    setCopiado(false)
    try {
      setInvitacion(await generarInvitacion(usuario.id))
    } catch (fallo) {
      setError(mensajeDeFallo(fallo, 'generó el enlace'))
    } finally {
      setGenerando(false)
    }
  }

  async function copiar() {
    if (!invitacion) return
    try {
      await navigator.clipboard.writeText(invitacion.enlace)
      setCopiado(true)
    } catch {
      // Sin permiso para el portapapeles: se selecciona el enlace para copiarlo a mano.
      const campo = document.getElementById('enlace-invitacion') as HTMLInputElement | null
      campo?.select()
      setError('No se pudo copiar solo. El enlace quedó seleccionado: cópialo con el menú o con Ctrl+C.')
    }
  }

  return (
    <>
      <p className="text-secundario">
        {usuario.tieneContrasena
          ? 'Ya tiene contraseña. Si la olvidó, genera un enlace para que defina una nueva.'
          : 'Genera el enlace y compártelo por el medio que uses con tu cliente. Con él define su contraseña.'}{' '}
        Sirve una sola vez; generar otro anula el anterior.
      </p>
      {impedimento ? (
        <div className="mt-3">
          <Aviso tipo="informacion">{impedimento}</Aviso>
        </div>
      ) : (
        <Boton variante={invitacion ? 'secundario' : 'principal'} className="mt-3" ocupado={generando} textoOcupado="Generando…" onClick={() => void generar()}>
          {invitacion ? 'Generar otro enlace' : 'Generar enlace de invitación'}
        </Boton>
      )}
      {invitacion && (
        <div className="mt-4 rounded-md border border-acento bg-panel p-4">
          <label htmlFor="enlace-invitacion" className="font-semibold">
            Enlace para {usuario.nombre}
          </label>
          <input
            id="enlace-invitacion"
            readOnly
            value={invitacion.enlace}
            onFocus={(evento) => evento.target.select()}
            aria-describedby="enlace-vence"
            className={`${CLASES_INPUT} mt-1.5 border-borde font-mono text-sm`}
            spellCheck={false}
          />
          <p id="enlace-vence" className="mt-2 text-sm text-secundario">
            Vence el {fechaHora(invitacion.expiraEn)}. No se vuelve a mostrar: si lo pierdes, genera otro.
          </p>
          <Boton className="mt-3" onClick={() => void copiar()}>
            <Copy aria-hidden className="size-5" />
            {copiado ? 'Enlace copiado' : 'Copiar enlace'}
          </Boton>
          <p className="sr-only" aria-live="polite">
            {copiado ? 'Enlace copiado.' : ''}
          </p>
        </div>
      )}
      <Aviso>{error}</Aviso>
    </>
  )
}
