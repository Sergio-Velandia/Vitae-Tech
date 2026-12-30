import { ChevronLeft, ChevronRight } from 'lucide-react'
import { useLayoutEffect, useRef, useState, type KeyboardEvent, type ReactNode } from 'react'
import { DIAS, diaCompleto, diaDeLaSemana, enElMes, entre, hoyEnColombia, MESES, partesDelDia, semanasDelMes, sumarDias, sumarMeses } from '../utilidades/fechas.ts'

/** Cuántos años ofrece la lista si el campo no tiene un límite: una compra vieja y una garantía larga caben. */
const ANIOS_ATRAS = 30
const ANIOS_ADELANTE = 20

interface Props {
  valor: string | null
  min?: string | undefined
  max?: string | undefined
  alElegir: (iso: string) => void
  /** Solo si el campo puede quedar vacío y no lo está. */
  alBorrar?: (() => void) | undefined
  alCerrar: () => void
}

/** Un mes con la semana desde el lunes. Las flechas mueven un día o una semana; Re Pág y Av Pág, un mes; con Mayús, un año. */
export function Calendario({ valor, min, max, alElegir, alBorrar, alCerrar }: Props) {
  const hoy = hoyEnColombia()
  const [actual, setActual] = useState(() => entre(valor ?? hoy, min, max))
  const tabla = useRef<HTMLTableElement>(null)
  /** Solo las teclas de la tabla llevan el foco al día: al cambiar el mes o el año con sus controles, se queda en ellos. */
  const enfocarDia = useRef(false)
  useLayoutEffect(() => {
    if (!enfocarDia.current) return
    enfocarDia.current = false
    tabla.current?.querySelector<HTMLElement>('[data-dia-actual]')?.focus()
  })

  const { anio, mes } = partesDelDia(actual)
  const ir = (iso: string) => setActual(entre(iso, min, max))
  const hayAntes = !min || sumarDias(`${actual.slice(0, 8)}01`, -1) >= min
  const hayDespues = !max || sumarMeses(`${actual.slice(0, 8)}01`, 1) <= max

  const hoyAnio = partesDelDia(hoy).anio
  const desde = Math.min(anio, min ? partesDelDia(min).anio : hoyAnio - ANIOS_ATRAS)
  const hasta = Math.max(anio, max ? partesDelDia(max).anio : hoyAnio + ANIOS_ADELANTE)
  const fueraDeRango = (numero: number) => {
    const clave = `${anio}-${String(numero + 1).padStart(2, '0')}`
    return Boolean((min && clave < min.slice(0, 7)) || (max && clave > max.slice(0, 7)))
  }

  function alPulsarTecla(evento: KeyboardEvent) {
    const destino = {
      ArrowLeft: () => sumarDias(actual, -1),
      ArrowRight: () => sumarDias(actual, 1),
      ArrowUp: () => sumarDias(actual, -7),
      ArrowDown: () => sumarDias(actual, 7),
      Home: () => sumarDias(actual, -diaDeLaSemana(actual)),
      End: () => sumarDias(actual, 6 - diaDeLaSemana(actual)),
      PageUp: () => sumarMeses(actual, evento.shiftKey ? -12 : -1),
      PageDown: () => sumarMeses(actual, evento.shiftKey ? 12 : 1),
    }[evento.key]
    if (!destino) return
    evento.preventDefault()
    enfocarDia.current = true
    ir(destino())
  }

  const titulo = `${MESES[mes]} de ${anio}`
  return (
    <div className="p-3">
      <div className="flex items-center gap-1">
        <Flecha nombre="Mes anterior" activa={hayAntes} alPulsar={() => ir(sumarMeses(actual, -1))}>
          <ChevronLeft aria-hidden className="size-5" />
        </Flecha>
        <select
          aria-label="Mes"
          value={mes}
          onChange={(evento) => ir(enElMes(actual, anio, Number(evento.target.value)))}
          className={`min-w-0 flex-1 ${LISTA}`}
        >
          {MESES.map((nombre, numero) => (
            <option key={nombre} value={numero} disabled={fueraDeRango(numero)}>
              {nombre}
            </option>
          ))}
        </select>
        <select aria-label="Año" value={anio} onChange={(evento) => ir(enElMes(actual, Number(evento.target.value), mes))} className={LISTA}>
          {Array.from({ length: hasta - desde + 1 }, (_, i) => hasta - i).map((numero) => (
            <option key={numero}>{numero}</option>
          ))}
        </select>
        <Flecha nombre="Mes siguiente" activa={hayDespues} alPulsar={() => ir(sumarMeses(actual, 1))}>
          <ChevronRight aria-hidden className="size-5" />
        </Flecha>
      </div>
      <p aria-live="polite" className="sr-only">
        {titulo}
      </p>
      {/* Seis semanas de alto siempre: al pasar de mes, los botones no cambian de sitio. */}
      <div className="mt-2 min-h-74">
        <table ref={tabla} role="grid" aria-label={titulo} onKeyDown={alPulsarTecla} className="w-full table-fixed border-collapse">
          <thead>
            <tr>
              {DIAS.map((nombre) => (
                <th key={nombre} scope="col" className="h-8 text-center text-sm font-normal text-secundario">
                  <span aria-hidden>{nombre.slice(0, 2)}</span>
                  <span className="sr-only">{nombre}</span>
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {semanasDelMes(anio, mes).map((semana, i) => (
              <tr key={i}>
                {semana.map((iso, columna) =>
                  iso === null ? (
                    <td key={columna}>&nbsp;</td>
                  ) : (
                    <td key={columna} aria-selected={iso === valor} className="p-0">
                      <button
                        type="button"
                        tabIndex={iso === actual ? 0 : -1}
                        data-dia-actual={iso === actual ? '' : undefined}
                        disabled={iso !== entre(iso, min, max)}
                        aria-label={diaCompleto(iso)}
                        aria-current={iso === hoy ? 'date' : undefined}
                        onClick={() => alElegir(iso)}
                        className={`flex h-11 w-full items-center justify-center rounded-md border disabled:text-secundario disabled:line-through ${iso === valor ? 'border-acento bg-acento font-semibold text-sobre-acento' : iso === hoy ? 'border-borde font-semibold hover:border-texto' : 'border-transparent enabled:hover:border-texto'}`}
                      >
                        {partesDelDia(iso).dia}
                      </button>
                    </td>
                  ),
                )}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div className="mt-1 flex justify-between">
        {hoy === entre(hoy, min, max) && <Accion alPulsar={() => alElegir(hoy)}>Hoy</Accion>}
        {alBorrar && <Accion alPulsar={alBorrar}>Borrar</Accion>}
        <Accion alPulsar={alCerrar}>Cerrar</Accion>
      </div>
    </div>
  )
}

const LISTA = 'min-h-11 rounded-md border border-borde bg-panel px-2 text-texto'

/** Sigue recibiendo el foco aunque no haya más meses: si se apagara, quien usa el teclado se quedaría sin lugar. */
function Flecha({ nombre, activa, alPulsar, children }: { nombre: string; activa: boolean; alPulsar: () => void; children: ReactNode }) {
  return (
    <button
      type="button"
      aria-label={nombre}
      aria-disabled={!activa}
      onClick={() => activa && alPulsar()}
      className="inline-flex size-11 shrink-0 items-center justify-center rounded-md text-texto aria-disabled:cursor-default aria-disabled:text-secundario"
    >
      {children}
    </button>
  )
}

function Accion({ alPulsar, children }: { alPulsar: () => void; children: string }) {
  return (
    <button type="button" onClick={alPulsar} className="inline-flex min-h-11 min-w-11 items-center justify-center rounded-md px-2 font-semibold underline-offset-4 hover:underline">
      {children}
    </button>
  )
}
