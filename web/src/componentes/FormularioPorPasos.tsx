// Un formulario largo en pasos, igual en el celular y en el escritorio: "Paso 2 de 3", el título del paso y los
// botones "Paso anterior" y "Siguiente: …". Todos los pasos quedan montados (ocultos), así el borrador y los errores
// de la API los alcanzan a todos.
import { useLayoutEffect, useRef, useState, type KeyboardEvent, type ReactNode, type SyntheticEvent } from 'react'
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
  /** El último paso repasa lo que se va a guardar: su botón va al final, después de leerlo. En `false`, todavía pide datos. */
  terminaEnRepaso?: boolean
  /**
   * Antes de avanzar o de terminar, después de validar el paso: un texto para quedarse y decir por qué (por ejemplo, si nada
   * cambió). En el último paso también: otra persona pudo hacer la misma corrección entre tanto.
   */
  alAvanzar?: (paso: number) => string | null
  alTerminar: () => Promise<void>
}

export function FormularioPorPasos(props: Props) {
  const { formulario, pasos, titulos, children, textoFinal, textoOcupado, cancelar, terminaEnRepaso = true, alAvanzar, alTerminar } = props
  const { paso, irA, total, campos } = pasos
  const ultimo = paso === total - 1
  const [detenido, setDetenido] = useState<string | null>(null)

  const cambioDePaso = useRef(-Infinity)

  const marco = useRef<HTMLDivElement>(null)
  const inicio = useRef<HTMLParagraphElement>(null)
  const titulo = useRef<HTMLHeadingElement>(null)
  /** Lo que se hace con la página cuando el paso nuevo ya está pintado. */
  const alPintar = useRef<(() => void) | null>(null)
  /** Dónde estaba la página, y qué tenía el foco, al dejar cada paso. */
  const salidas = useRef(new Map<number, { altura: number; foco: HTMLElement | null }>())
  /** El campo en el que se pulsó Enter. Con el dedo no se guarda: devolverle el foco abriría el teclado del celular. */
  const conEnter = useRef<HTMLElement | null>(null)

  // Sin dependencias: lo pendiente se deja en el mismo instante en que se cambia de paso, y se hace una sola vez.
  useLayoutEffect(() => {
    alPintar.current?.()
    alPintar.current = null
  })

  function avanzar() {
    salidas.current.set(paso, { altura: window.scrollY, foco: conEnter.current })
    conEnter.current = null
    // El foco va sin mover la página: el navegador centra el título y deja a la vista el encabezado de arriba.
    alPintar.current = () => {
      titulo.current?.focus({ preventScroll: true })
      const { top } = inicio.current!.getBoundingClientRect()
      if (top < 0 || titulo.current!.getBoundingClientRect().bottom > window.innerHeight) inicio.current!.scrollIntoView({ block: 'start' })
    }
    cambiarDePaso(paso + 1)
  }

  function volver() {
    const salida = salidas.current.get(paso - 1)
    // Al punto donde se dejó: la misma altura y el foco en lo que se usó para avanzar, casi siempre el botón "Siguiente".
    alPintar.current = () => {
      const foco = salida?.foco ?? marco.current?.querySelector<HTMLElement>('button[type="submit"]')
      foco?.focus({ preventScroll: true })
      if (salida && salida.altura !== window.scrollY) window.scrollTo(0, salida.altura)
    }
    cambiarDePaso(paso - 1)
  }

  function cambiarDePaso(nuevo: number) {
    cambioDePaso.current = performance.now()
    irA(nuevo)
  }

  function recordarEnter(evento: KeyboardEvent) {
    conEnter.current = evento.key === 'Enter' && (evento.target as Element).matches('input, select') ? (evento.target as HTMLElement) : null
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
    avanzar()
  }

  return (
    <div
      ref={marco}
      onKeyDownCapture={recordarEnter}
      onPointerDownCapture={() => (conEnter.current = null)}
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
        leerAntes={ultimo && terminaEnRepaso}
        antes={
          paso > 0 && (
            <Boton
              variante="secundario"
              onClick={() => {
                setDetenido(null)
                volver()
              }}
            >
              Paso anterior
            </Boton>
          )
        }
      >
        <p ref={inicio} className="scroll-mt-4 text-secundario" aria-live="polite">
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
