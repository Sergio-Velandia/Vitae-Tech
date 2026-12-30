// La línea de vida del equipo: todos sus eventos en el tiempo (alta, servicios, cambios de componente, correcciones,
// baja), lo más reciente primero. Cada uno es una línea con su fecha, su icono, su título y un resumen; el detalle se abre
// al tocarla. Las etapas de un servicio (Ingreso, Diagnóstico, Tratamiento, Entrega) son otro nivel y van en su detalle: solo
// el servicio en curso empieza abierto.
import { ChevronDown } from 'lucide-react'
import { useEffect, useId, useState } from 'react'
import { SesionTerminada } from '../api/errores.ts'
import { pedir } from '../api/cliente.ts'
import { obtenerHistorial, rutaHistorial, rutaPartesInternas, TAMANO_HISTORIAL } from '../api/equipos.ts'
import type { Equipo, EventoHistorial, ListaPaginada, ParteInterna } from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import { useUsuario } from '../sesion/contexto.ts'
import { anclaDeServicio, fechaHora, mesCorto, partesDeFecha, quien } from '../utilidades/formato.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { Aviso } from './Aviso.tsx'
import { Boton } from './Boton.tsx'
import { ContextoLinea, useLinea, type Linea } from './lineaDeVida/contexto.ts'
import { DetalleEvento } from './lineaDeVida/DetalleEvento.tsx'
import { resumir } from './lineaDeVida/resumen.ts'
import { ParteInternaDelEvento } from './ParteInternaDelEvento.tsx'
import { TARJETA } from './tarjeta.ts'

/**
 * La parte interna de todos los eventos, en una sola petición. Solo la pide el técnico: en la sesión del cliente
 * esta ruta nunca se llama (la prueba de centinelas lo comprueba).
 */
function usePartesInternas(equipoId: string, esAdmin: boolean) {
  const [partes, setPartes] = useState<{ equipoId: string; mapa: Map<string, ParteInterna> } | 'error' | null>(null)
  useEffect(() => {
    if (!esAdmin) return
    const control = new AbortController()
    pedir<ListaPaginada<ParteInterna>>(rutaPartesInternas(equipoId), { senal: control.signal }).then(
      (lista) => setPartes({ equipoId, mapa: new Map(lista.elementos.map((parte) => [parte.eventoId, parte])) }),
      (fallo: unknown) => {
        if (!control.signal.aborted && !(fallo instanceof SesionTerminada)) setPartes('error')
      },
    )
    return () => control.abort()
  }, [equipoId, esAdmin])
  return partes
}

export function LineaDeVida({ equipo }: { equipo: Equipo }) {
  const esAdmin = useUsuario().rol === 'admin'
  const [primera, reintentar] = useConsulta<ListaPaginada<EventoHistorial>>(rutaHistorial(equipo.id, 1))
  const partes = usePartesInternas(equipo.id, esAdmin)
  const linea: Linea = {
    equipo,
    esAdmin,
    partes: partes && partes !== 'error' && partes.equipoId === equipo.id ? partes.mapa : null,
  }

  return (
    <section aria-labelledby="linea-de-vida" className="mt-12">
      <h2 id="linea-de-vida" className="text-2xl font-semibold">
        Línea de vida
      </h2>
      {partes === 'error' && (
        <div className="mt-3 max-w-prose">
          <Aviso>No se cargó la parte interna de los eventos. Recarga la página para intentarlo de nuevo.</Aviso>
        </div>
      )}
      <div className="mt-1">
        {primera.estado === 'cargando' && <CargaEnPagina texto="Cargando la línea de vida" />}
        {primera.estado === 'error' && <ErrorEnPagina error={primera.error} alReintentar={reintentar} />}
        {primera.estado === 'lista' && (
          <ContextoLinea value={linea}>
            <Eventos equipoId={equipo.id} primera={primera.datos} />
          </ContextoLinea>
        )}
      </div>
    </section>
  )
}

/** Los eventos de la primera página y, si hay más de 100, un botón para traer los siguientes. */
function Eventos({ equipoId, primera }: { equipoId: string; primera: ListaPaginada<EventoHistorial> }) {
  const [mas, setMas] = useState<{ eventos: EventoHistorial[]; ultimaPagina: number }>({ eventos: [], ultimaPagina: 1 })
  const [cargando, setCargando] = useState(false)
  const [error, setError] = useState(false)
  // Sin repetir: si se registra algo mientras tanto, los eventos se corren y el último de una página vuelve en la siguiente.
  const porId = new Map([...primera.elementos, ...mas.eventos].map((evento) => [evento.id, evento]))
  const eventos = [...porId.values()]

  async function cargarMas() {
    setCargando(true)
    setError(false)
    try {
      const numero = mas.ultimaPagina + 1
      const siguiente = await obtenerHistorial(equipoId, numero)
      setMas((anteriores) => ({ eventos: [...anteriores.eventos, ...siguiente.elementos], ultimaPagina: numero }))
    } catch (fallo) {
      if (!(fallo instanceof SesionTerminada)) setError(true)
    } finally {
      setCargando(false)
    }
  }

  return (
    <>
      <p className="text-secundario">
        {primera.total === 1 ? '1 evento.' : `${primera.total} eventos, del más reciente al más antiguo.`}
      </p>
      <ol className={`mt-4 px-2.5 pt-4 sm:px-5 sm:pt-5 ${TARJETA}`}>
        {eventos.map((evento, i) => (
          <ElementoLinea key={evento.id} evento={evento} anterior={eventos[i - 1]} ultimo={i === eventos.length - 1} porId={porId} />
        ))}
      </ol>
      {eventos.length < primera.total && mas.ultimaPagina * TAMANO_HISTORIAL < primera.total && (
        <div className="mt-6 flex flex-col items-start gap-2">
          <Boton variante="secundario" ocupado={cargando} textoOcupado="Cargando eventos…" onClick={() => void cargarMas()}>
            Mostrar más eventos
          </Boton>
          <Aviso>{error ? 'No se cargaron los eventos siguientes. Revisa tu conexión y vuelve a intentarlo.' : null}</Aviso>
        </div>
      )}
    </>
  )
}

/** Una parte interna guardada en un evento que no es un servicio (se muestra solo si existe). */
function ParteInternaDeOtroEvento({ evento }: { evento: EventoHistorial }) {
  const { equipo, esAdmin, partes } = useLinea()
  const parte = partes?.get(evento.id)
  if (!esAdmin || evento.tipo === 'servicio' || !parte) return null
  return <ParteInternaDelEvento equipo={equipo} eventoId={evento.id} evento={`el evento del ${fechaHora(evento.fecha)}`} parte={parte} />
}

interface PropsElemento {
  evento: EventoHistorial
  /** El que va encima, más reciente: si es del mismo mes, el mes no se repite. */
  anterior: EventoHistorial | undefined
  ultimo: boolean
  porId: Map<string, EventoHistorial>
}

function ElementoLinea({ evento, anterior, ultimo, porId }: PropsElemento) {
  const { equipo } = useLinea()
  const enCurso = evento.servicio !== null && !evento.servicio.entregado
  const [abierto, setAbierto] = useState(enCurso)
  const idDetalle = useId()
  const { icono: Icono, titulo, resumen } = resumir(evento, equipo.codigoQr, porId)
  const cuando = partesDeFecha(evento.fecha)
  const previo = anterior && partesDeFecha(anterior.fecha)
  const otroAnio = previo !== undefined && previo.anio !== cuando.anio
  const otroMes = !previo || otroAnio || previo.mes !== cuando.mes

  return (
    // Un mes nuevo se separa y se nombra; un año nuevo, además, lleva una línea encima.
    <li className={otroAnio ? 'mt-4 border-t border-borde pt-8' : previo && otroMes ? 'mt-4' : ''}>
      <article
        id={evento.servicio ? anclaDeServicio(evento.servicio.numeroOrden) : undefined}
        tabIndex={-1}
        aria-labelledby={`evento-${evento.id}`}
        className="relative grid grid-cols-[3.25rem_2.25rem_minmax(0,1fr)] gap-x-3 pb-6 outline-none sm:grid-cols-[4rem_2.5rem_minmax(0,1fr)] sm:gap-x-4"
      >
        {!ultimo && (
          // En el celular, el detalle abierto usa todo el ancho: ahí la línea se interrumpe para no cruzarlo.
          <span
            aria-hidden
            className={`absolute top-9 -bottom-4 left-[5.125rem] w-0.5 -translate-x-1/2 bg-borde/60 sm:top-10 sm:left-[6.25rem] ${abierto ? 'max-sm:hidden' : ''}`}
          />
        )}
        <time dateTime={evento.fecha} className="pt-0.5 text-right leading-tight">
          <span className="sr-only">{fechaHora(evento.fecha)}</span>
          <span aria-hidden>
            <span className="block font-mono text-secundario">{cuando.dia}</span>
            {otroMes && <span className="mt-0.5 block text-xs font-semibold whitespace-nowrap sm:text-sm">{mesCorto(evento.fecha)}</span>}
          </span>
        </time>
        <span
          aria-hidden
          className={`relative flex size-9 items-center justify-center rounded-md border sm:size-10 ${enCurso ? 'border-acento bg-acento text-sobre-acento' : 'border-borde bg-panel'}`}
        >
          <Icono className="size-5" />
        </span>
        <div className="relative min-h-11 pr-6 sm:pr-8">
          <h3 id={`evento-${evento.id}`} className="leading-tight font-semibold">
            {/* El botón ocupa toda la línea, con el resumen incluido. */}
            <button
              type="button"
              aria-expanded={abierto}
              aria-controls={idDetalle}
              onClick={() => setAbierto((valor) => !valor)}
              className="min-h-11 w-full pb-5 text-left"
            >
              {titulo}
            </button>
          </h3>
          {resumen && <p className="pointer-events-none -mt-5 truncate text-sm text-secundario">{resumen}</p>}
          <ChevronDown aria-hidden className={`pointer-events-none absolute top-2 right-0 size-5 text-secundario ${abierto ? 'rotate-180' : ''}`} />
        </div>
        <div id={idDetalle} hidden={!abierto} className="col-span-3 mt-3 min-w-0 max-w-3xl sm:col-span-1 sm:col-start-3">
          {abierto && (
            <>
              <p className="text-sm text-secundario">
                {fechaHora(evento.fecha)}.
                {/* Lo normal es que lo registre el técnico: solo se dice cuando no. */}
                {evento.rolAutor !== 'admin' && ` Lo registró ${quien(evento.rolAutor)}.`}
              </p>
              <DetalleEvento evento={evento} porId={porId} />
              <ParteInternaDeOtroEvento evento={evento} />
            </>
          )}
        </div>
      </article>
    </li>
  )
}
