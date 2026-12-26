// Un formulario largo en pasos, igual en el celular y en el escritorio: "Paso 2 de 3", el título del paso y los
// botones "Paso anterior" y "Siguiente: …". Todos los pasos quedan montados (ocultos), así el borrador y los errores
// de la API los alcanzan a todos.
import { useRef, useState, type ReactNode, type SyntheticEvent } from 'react'
import type { Pasos } from '../utilidades/usePasos.ts'
import { Aviso } from './Aviso.tsx'
import { Boton } from './Boton.tsx'
import { Formulario } from './Formulario.tsx'

/**
 * Al cambiar de paso, los botones cambian de sitio debajo del dedo. Durante este tiempo no responden: el segundo toque
 * de un toque doble volvía al paso anterior, caía en "Cancelar" o enviaba un paso que nadie había visto.
 */
export const PAUSA_ENTRE_PASOS_MS = 500

type PropsFormulario = Parameters<typeof Formulario>[0]

interface Props {
  formulario: PropsFormulario['formulario'] & {
    enviar: (accion: null, soloCampos?: readonly string[]) => Promise<boolean>
  }
  pasos: Pasos
  titulos: readonly string[]
  /** El contenido de cada paso, en orden. */
  children: ReactNode[]
  textoFinal: string
  textoOcupado: string
  cancelar: string
  /**
   * Antes de avanzar o de terminar, después de validar el paso: un texto para quedarse y decir por qué (por ejemplo, si nada
   * cambió). En el último paso también: otra persona pudo hacer la misma corrección entre tanto.
   */
  alAvanzar?: (paso: number) => string | null
  alTerminar: () => Promise<void>
}

export function FormularioPorPasos(props: Props) {
  const { formulario, pasos, titulos, children, textoFinal, textoOcupado, cancelar, alAvanzar, alTerminar } = props
  const { paso, irA, titulo, total, campos } = pasos
  const ultimo = paso === total - 1
  const [detenido, setDetenido] = useState<string | null>(null)

  const cambioDePaso = useRef(-Infinity)

  function cambiarDePaso(nuevo: number) {
    cambioDePaso.current = performance.now()
    irA(nuevo)
  }

  function frenarToqueDoble(evento: SyntheticEvent) {
    if (performance.now() - cambioDePaso.current >= PAUSA_ENTRE_PASOS_MS) return
    const enBoton = evento.type === 'submit' || (evento.target as Element).closest('button, a') !== null
    if (!enBoton) return
    evento.preventDefault()
    evento.stopPropagation()
  }

  async function enviar() {
    setDetenido(null)
    if (ultimo) {
      const razon = alAvanzar?.(paso) ?? null
      return razon ? setDetenido(razon) : alTerminar()
    }
    if (!(await formulario.enviar(null, campos[paso]))) return
    const razon = alAvanzar?.(paso) ?? null
    if (razon) {
      setDetenido(razon)
      return
    }
    cambiarDePaso(paso + 1)
  }

  return (
    <div
      onClickCapture={frenarToqueDoble}
      onSubmitCapture={frenarToqueDoble}
      // Quien ya escribe en el paso nuevo no está repitiendo un toque.
      onInputCapture={() => (cambioDePaso.current = -Infinity)}
    >
      <Formulario
        formulario={formulario}
        alEnviar={enviar}
        textoEnviar={ultimo ? textoFinal : `Siguiente: ${titulos[paso + 1]!.toLowerCase()}`}
        textoOcupado={textoOcupado}
        cancelar={cancelar}
        antes={
          paso > 0 && (
            <Boton
              variante="secundario"
              onClick={() => {
                setDetenido(null)
                cambiarDePaso(paso - 1)
              }}
            >
              Paso anterior
            </Boton>
          )
        }
      >
        <p className="text-secundario" aria-live="polite">
          Paso {paso + 1} de {total}
        </p>
        <h2 ref={titulo} tabIndex={-1} className="text-2xl font-semibold outline-none">
          {titulos[paso]}
        </h2>
        {children.map((contenido, i) => (
          <div key={i} hidden={paso !== i} className="space-y-6">
            {contenido}
          </div>
        ))}
        <Aviso tipo="informacion">{detenido}</Aviso>
      </Formulario>
    </div>
  )
}
