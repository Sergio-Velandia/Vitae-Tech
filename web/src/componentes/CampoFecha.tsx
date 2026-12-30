import { CalendarDays } from 'lucide-react'
import { useLayoutEffect, useRef, useState, type FocusEvent, type KeyboardEvent } from 'react'
import { errorDeFecha, escribirFecha, leerFecha } from '../utilidades/fechas.ts'
import { Calendario } from './Calendario.tsx'
import { CLASES_INPUT, Etiqueta, MensajeDeCampo, Pista } from './Campo.tsx'
import { descripcionDe } from './descripcion.ts'

interface Props {
  id: string
  etiqueta: string
  /** "2026-03-15". Lo que todavía no es una fecha llega tal como se escribió, para que la validación lo diga y no se pierda. */
  valor: string
  alCambiar: (valor: string) => void
  alSalir?: () => void
  error?: string | undefined
  pista?: string
  opcional?: boolean
  min?: string
  max?: string
}

/** Con el dedo, el selector del teléfono es mejor que cualquiera nuestro. */
const conElDedo = () => typeof window.matchMedia === 'function' && window.matchMedia('(pointer: coarse)').matches

const MARGEN = 8
/** El de `w-84`: siete días de 44 px, sus márgenes y el borde. */
const ANCHO = '21rem'

/** Un campo de fecha: se escribe a mano (dd/mm/aaaa) o se elige en el calendario. En una pantalla táctil, abre el del teléfono. */
export function CampoFecha(props: Props) {
  const { id, etiqueta, opcional, pista, error } = props
  const [tactil] = useState(conElDedo)
  return (
    <div>
      <Etiqueta para={id} opcional={opcional}>
        {etiqueta}
      </Etiqueta>
      {tactil ? <DelTelefono {...props} /> : <ConCalendario {...props} />}
      <Pista id={id}>{pista}</Pista>
      <MensajeDeCampo id={`${id}-error`} error={error} />
    </div>
  )
}

const clases = (error: string | undefined) => `${CLASES_INPUT} ${error ? 'border-texto ring-1 ring-texto ring-inset' : 'border-borde'}`

function DelTelefono({ id, valor, alCambiar, alSalir, error, pista, min, max }: Props) {
  return (
    <input
      id={id}
      type="date"
      value={errorDeFecha(valor) ? '' : valor}
      min={min}
      max={max}
      onChange={(evento) => alCambiar(evento.target.value)}
      onBlur={alSalir}
      aria-invalid={error ? true : undefined}
      aria-describedby={descripcionDe(id, pista)}
      className={`mt-1.5 ${clases(error)}`}
    />
  )
}

function ConCalendario({ id, etiqueta, valor, alCambiar, alSalir, error, pista, opcional, min, max }: Props) {
  const [texto, setTexto] = useState(() => escribirFecha(valor))
  const [abierto, setAbierto] = useState(false)
  const boton = useRef<HTMLButtonElement>(null)
  const dialogo = useRef<HTMLDialogElement>(null)

  // Mientras se escribe "5/3/2026" no se toca lo escrito. Si el valor cambió por fuera (un borrador, datos nuevos), manda el valor.
  const [anterior, setAnterior] = useState(valor)
  if (valor !== anterior) {
    setAnterior(valor)
    if ((leerFecha(texto) ?? texto.trim()) !== valor) setTexto(escribirFecha(valor))
  }

  useLayoutEffect(() => {
    const ventana = dialogo.current
    if (!abierto || !ventana || !boton.current) return undefined
    // El navegador se encarga del foco atrapado, de Escape y de que nada de atrás responda.
    if (!ventana.open) ventana.showModal()
    const campo = boton.current.parentElement!
    const alCambiarElAncho = () => ubicar(ventana, campo.getBoundingClientRect())
    alCambiarElAncho()
    ventana.querySelector<HTMLElement>('[data-dia-actual]')?.focus({ preventScroll: true })
    // Lo que rodea la ventana también es el <dialog>: un clic ahí la cierra.
    const alPulsar = (evento: MouseEvent) => evento.target === ventana && ventana.close()
    ventana.addEventListener('click', alPulsar)
    window.addEventListener('resize', alCambiarElAncho)
    return () => {
      ventana.removeEventListener('click', alPulsar)
      window.removeEventListener('resize', alCambiarElAncho)
    }
  }, [abierto])

  function abrir() {
    setTexto(escribirFecha(valor))
    setAbierto(true)
  }

  function escribir(nuevo: string) {
    setTexto(nuevo)
    alCambiar(leerFecha(nuevo) ?? nuevo.trim())
  }

  function elegir(iso: string) {
    setTexto(escribirFecha(iso))
    alCambiar(iso)
    dialogo.current?.close()
  }

  function alDejarElCampo(evento: FocusEvent<HTMLDivElement>) {
    // Pasar al botón o al calendario no es salir del campo.
    if (dialogo.current?.open || evento.currentTarget.contains(evento.relatedTarget)) return
    setTexto(escribirFecha(valor))
    alSalir?.()
  }

  function alPulsarTecla(evento: KeyboardEvent) {
    // La misma tecla que abre el calendario de un campo de fecha del navegador.
    if (evento.key !== 'ArrowDown' || !evento.altKey) return
    evento.preventDefault()
    abrir()
  }

  return (
    <div className="relative mt-1.5" onBlur={alDejarElCampo}>
      <input
        id={id}
        type="text"
        autoComplete="off"
        placeholder="dd/mm/aaaa"
        value={texto}
        onChange={(evento) => escribir(evento.target.value)}
        onKeyDown={alPulsarTecla}
        aria-invalid={error ? true : undefined}
        aria-describedby={`${id}-formato ${descripcionDe(id, pista)}`}
        className={`${clases(error)} pr-14`}
      />
      <span id={`${id}-formato`} className="sr-only">
        Escribe día/mes/año, por ejemplo 15/03/2026.
      </span>
      <button
        ref={boton}
        type="button"
        aria-label={`Abrir calendario: ${etiqueta}`}
        aria-haspopup="dialog"
        aria-expanded={abierto}
        onClick={abrir}
        className="absolute inset-y-0.5 right-0.5 inline-flex w-11 items-center justify-center rounded-md text-secundario hover:text-texto"
      >
        <CalendarDays aria-hidden className="size-5" />
      </button>
      <dialog
        ref={dialogo}
        aria-label={`Calendario: ${etiqueta}`}
        // Al cerrarse, por donde sea, el foco vuelve al botón que lo abrió.
        onClose={() => {
          setAbierto(false)
          boton.current?.focus()
        }}
        className="absolute right-auto bottom-auto m-0 max-h-none w-84 max-w-[calc(100vw-1rem)] rounded-md border border-borde bg-panel text-texto backdrop:bg-transparent"
      >
        {abierto && (
          <Calendario
            valor={leerFecha(texto)}
            min={min}
            max={max}
            alElegir={elegir}
            alBorrar={opcional && valor ? () => elegir('') : undefined}
            alCerrar={() => dialogo.current?.close()}
          />
        )}
      </dialog>
    </div>
  )
}

/** Debajo del campo; si no cabe, encima; y si tampoco, donde se vea entero. */
function ubicar(ventana: HTMLElement, campo: DOMRect) {
  const alto = ventana.offsetHeight
  const debajo = campo.bottom + MARGEN / 2
  const encima = campo.top - alto - MARGEN / 2
  const cabe = (arriba: number) => arriba >= MARGEN && arriba + alto <= window.innerHeight - MARGEN
  const arriba = cabe(debajo) ? debajo : cabe(encima) ? encima : Math.max(MARGEN, window.innerHeight - alto - MARGEN)
  ventana.style.top = `${arriba + window.scrollY}px`
  // El tope a lo ancho es de CSS: si la ventana se achica, el calendario no se sale ni un instante, sin esperar a esta función.
  ventana.style.left = `clamp(${MARGEN}px, ${campo.left + window.scrollX}px, 100% - ${ANCHO} - ${MARGEN}px)`
}
