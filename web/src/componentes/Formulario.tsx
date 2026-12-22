import type { ReactNode } from 'react'
import { FalloAlEnviar } from '../arranque/EnPagina.tsx'
import type { useFormulario } from '../utilidades/useFormulario.ts'
import { alEnviar } from '../utilidades/useFormulario.ts'
import { Aviso } from './Aviso.tsx'
import { Boton, EnlaceBoton, type Variante } from './Boton.tsx'

interface PropsFormulario {
  formulario: Pick<
    ReturnType<typeof useFormulario>,
    'enviando' | 'mensaje' | 'fallo' | 'cerrarFallo' | 'borradorRecuperado' | 'descartarBorrador'
  >
  alEnviar: () => Promise<unknown>
  textoEnviar: string
  textoOcupado: string
  /** La del botón de enviar: "delicada" para rechazar, dar de baja o desactivar. */
  variante?: Variante
  /** A dónde lleva "Cancelar". */
  cancelar: string
  /** Si guarda borrador en la pestaña, lo dice debajo del botón. */
  conBorrador?: boolean
  children: ReactNode
  /** Botones antes del de enviar (por ejemplo, "Paso anterior"). */
  antes?: ReactNode
}

/** El marco de un formulario de la app: aviso de borrador, falla del sistema, campos, mensaje general y botones. */
export function Formulario({ formulario, alEnviar: accion, textoEnviar, textoOcupado, variante, cancelar, conBorrador = true, children, antes }: PropsFormulario) {
  return (
    <div className="mt-6 max-w-2xl">
      {formulario.borradorRecuperado && (
        <div className="mb-6">
          <Aviso tipo="informacion">
            <p>Recuperamos lo que habías escrito en esta pestaña.</p>
            <button
              type="button"
              onClick={formulario.descartarBorrador}
              className="mt-1 inline-flex min-h-11 items-center font-semibold underline underline-offset-4"
            >
              Empezar de cero
            </button>
          </Aviso>
        </div>
      )}
      {formulario.fallo && (
        <div className="mb-6">
          <FalloAlEnviar fallo={formulario.fallo} alCerrar={formulario.cerrarFallo} />
        </div>
      )}
      <form noValidate onSubmit={alEnviar(accion)} className="space-y-6">
        {children}
        <Aviso>{formulario.mensaje}</Aviso>
        <div className="flex flex-wrap items-center gap-3">
          {antes}
          <Boton type="submit" variante={variante} ocupado={formulario.enviando} textoOcupado={textoOcupado}>
            {textoEnviar}
          </Boton>
          <EnlaceBoton a={cancelar} variante="secundario">
            Cancelar
          </EnlaceBoton>
        </div>
        {conBorrador && (
          <p className="text-sm text-secundario">Lo que escribes se guarda en esta pestaña hasta que lo envíes.</p>
        )}
      </form>
    </div>
  )
}
