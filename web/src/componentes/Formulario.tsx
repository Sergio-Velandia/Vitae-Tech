import type { ReactNode } from 'react'
import { FalloAlEnviar } from '../arranque/EnPagina.tsx'
import type { useFormulario } from '../utilidades/useFormulario.ts'
import { alEnviar } from '../utilidades/useFormulario.ts'
import { Aviso } from './Aviso.tsx'
import { AvisoDeConflicto } from './AvisoDeConflicto.tsx'
import { Boton, EnlaceBoton, type Variante } from './Boton.tsx'

interface PropsFormulario {
  formulario: Pick<
    ReturnType<typeof useFormulario>,
    'enviando' | 'mensaje' | 'fallo' | 'cerrarFallo' | 'borradorRecuperado' | 'descartarBorrador' | 'conflicto' | 'escrito'
  >
  alEnviar: () => Promise<unknown>
  textoEnviar: string
  textoOcupado: string
  /** La del botón de enviar: "delicada" para rechazar, dar de baja o desactivar. */
  variante?: Variante
  /** A dónde lleva "Cancelar". */
  cancelar: string
  children: ReactNode
  /** Botones antes del de enviar (por ejemplo, "Paso anterior"). */
  antes?: ReactNode
  /** Lo que hay encima se lee antes de aceptar: los botones van al final y no se quedan a la vista. */
  leerAntes?: boolean
}

/** El marco de un formulario: aviso de borrador, falla del sistema, datos que cambiaron, campos, mensaje general y botones. */
export function Formulario({ formulario, alEnviar: accion, textoEnviar, textoOcupado, variante, cancelar, children, antes, leerAntes = variante === 'delicada' }: PropsFormulario) {
  const { conflicto } = formulario
  const impedido = conflicto !== null && 'impedimento' in conflicto
  return (
    <div className="mt-6">
      {formulario.borradorRecuperado && !conflicto && (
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
      {conflicto && <AvisoDeConflicto conflicto={conflicto} escrito={formulario.escrito()} />}
      <form noValidate onSubmit={alEnviar(accion)} className="space-y-6">
        {children}
        <Aviso>{formulario.mensaje}</Aviso>
        <div className={`flex flex-wrap items-center gap-3 ${leerAntes ? '' : 'botones-a-la-vista'}`}>
          {antes}
          {!impedido && (
            <Boton type="submit" variante={variante} ocupado={formulario.enviando} textoOcupado={textoOcupado}>
              {textoEnviar}
            </Boton>
          )}
          <EnlaceBoton a={cancelar} variante="secundario">
            {impedido ? 'Salir sin guardar' : 'Cancelar'}
          </EnlaceBoton>
        </div>
      </form>
    </div>
  )
}
