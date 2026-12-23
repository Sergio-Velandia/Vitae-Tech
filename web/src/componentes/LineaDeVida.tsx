// La línea de vida del equipo: todos sus eventos en el tiempo (alta, servicios, cambios de componente, correcciones,
// baja), lo más reciente primero. Cada uno es una línea con su fecha, su icono, su título y un resumen; el detalle se abre
// al tocarla. Las etapas de un servicio (Ingreso, Diagnóstico, Tratamiento, Entrega) son otro nivel y van en su detalle: solo
// el servicio en curso empieza abierto.
import { Archive, Ban, Camera, ChevronDown, ClipboardCheck, Cpu, PenLine, Plus, Wrench, type LucideIcon } from 'lucide-react'
import { createContext, use, useEffect, useId, useState } from 'react'
import { Link } from 'react-router'
import { SesionTerminada } from '../api/errores.ts'
import { pedir, pedirArchivo } from '../api/cliente.ts'
import { obtenerHistorial, rutaEvidencia, rutaFicha, rutaHistorial, rutaPartesInternas, TAMANO_HISTORIAL } from '../api/equipos.ts'
import type {
  CambioComponente,
  Correccion,
  Equipo,
  EventoHistorial,
  Evidencia,
  ListaPaginada,
  ParteInterna,
  Servicio,
} from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import {
  anclaDeServicio,
  diaYMes,
  fecha,
  fechaHora,
  mesCorto,
  partesDeFecha,
  NOMBRE_ETAPA,
  NOMBRE_EVIDENCIA,
  nombreCampo,
  numeroOrden,
  quien,
  tamanoArchivo,
  valorCampo,
} from '../utilidades/formato.ts'
import { guardarArchivo } from '../utilidades/guardarArchivo.ts'
import { useArchivo } from '../utilidades/useArchivo.ts'
import { TARJETA } from './tarjeta.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { useUsuario } from '../sesion/contexto.ts'
import { AccionesDeServicio } from './AccionesDeServicio.tsx'
import { Aviso } from './Aviso.tsx'
import { Boton } from './Boton.tsx'
import { ImagenProtegida } from './ImagenProtegida.tsx'
import { ParteInternaDelEvento } from './ParteInternaDelEvento.tsx'
import { CampoComparado } from './TextoComparado.tsx'

interface Linea {
  equipo: Equipo
  esAdmin: boolean
  /** Solo en la sesión del técnico: la parte interna vigente de cada evento. null mientras carga o si falló. */
  partes: Map<string, ParteInterna> | null
}

const ContextoLinea = createContext<Linea | null>(null)
const useLinea = () => use(ContextoLinea)!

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
      <ol className={`mt-4 max-w-3xl px-2.5 pt-4 sm:px-5 sm:pt-5 ${TARJETA}`}>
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

interface Resumen {
  icono: LucideIcon
  titulo: string
  resumen: string | null
}

/** Un icono por tipo de evento, siempre con su título en texto, y lo principal en una línea. */
function resumir(evento: EventoHistorial, codigo: string, porId: Map<string, EventoHistorial>): Resumen {
  switch (evento.tipo) {
    case 'alta':
      return { icono: Plus, titulo: 'Alta', resumen: evento.rolAutor === 'admin' ? 'Registro del equipo' : 'Lo registró el cliente' }
    case 'confirmacion':
      return { icono: ClipboardCheck, titulo: 'Confirmación', resumen: 'El técnico activó el equipo' }
    case 'rechazo':
      return { icono: Ban, titulo: 'Rechazo', resumen: evento.motivo }
    case 'baja':
      return { icono: Archive, titulo: 'Baja', resumen: evento.motivo }
    case 'servicio':
      return {
        icono: Wrench,
        titulo: evento.servicio ? `Servicio N.º ${numeroOrden(evento.servicio.numeroOrden)}` : 'Servicio',
        resumen: evento.servicio && estadoDelServicio(evento.servicio, partesDeFecha(evento.fecha).anio),
      }
    case 'cambio_componente':
      return { icono: Cpu, ...resumirCambio(evento.cambio, codigo) }
    case 'correccion': {
      const foto = evento.correccion && tituloDeFoto(evento.correccion)
      return foto
        ? { icono: Camera, titulo: foto, resumen: evento.correccion?.motivo ?? null }
        : { icono: PenLine, titulo: 'Corrección', resumen: evento.correccion && queCorrige(evento.correccion, porId, true) }
    }
    default:
      return { icono: PenLine, titulo: 'Evento', resumen: null }
  }
}

/** En qué va o cuándo se entregó. El año solo se dice si no es el del ingreso, que ya se lee al lado. */
function estadoDelServicio(servicio: Servicio, anio: number): string {
  if (!servicio.entregado) return `En curso, en ${NOMBRE_ETAPA[servicio.etapaActual]}`
  const entrega = servicio.etapas.find((etapa) => etapa.etapa === 'entrega')
  if (!entrega) return 'Entregado'
  return `Entregado el ${partesDeFecha(entrega.fecha).anio === anio ? diaYMes(entrega.fecha) : fecha(entrega.fecha)}`
}

function resumirCambio(cambio: CambioComponente | null, codigo: string): Omit<Resumen, 'icono'> {
  if (!cambio) return { titulo: 'Cambio de componente', resumen: null }
  if (cambio.equipoCodigo !== codigo) {
    return cambio.equipoOrigenCodigo === codigo
      ? { titulo: 'Pieza que salió de este equipo', resumen: `${cambio.componente}, pasó a ${cambio.equipoCodigo}` }
      : { titulo: 'Pieza que llegó de otro equipo', resumen: `${cambio.componente}, vino de ${cambio.equipoCodigo}` }
  }
  const { antes, despues } = cambio
  const que = antes && despues ? `${antes} pasó a ${despues}` : despues ? `se instaló ${despues}` : `se retiró ${antes}`
  return { titulo: 'Cambio de componente', resumen: `${cambio.componente}: ${que}` }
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
        <div id={idDetalle} hidden={!abierto} className="col-span-3 mt-3 min-w-0 sm:col-span-1 sm:col-start-3">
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

function DetalleEvento({ evento, porId }: { evento: EventoHistorial; porId: Map<string, EventoHistorial> }) {
  switch (evento.tipo) {
    case 'alta':
      return (
        <>
          <p className="mt-1">Registro del equipo en Vitae Tech.</p>
          <Texto nombre="Qué le pasaba al equipo">{evento.queLePasa}</Texto>
        </>
      )
    case 'confirmacion':
      return (
        <p className="mt-1">
          {evento.versionAnterior == null
            ? 'El técnico revisó el registro y activó el equipo.'
            : esObjeto(evento.versionAnterior) && evento.versionAnterior.ficha === null
              ? 'El técnico revisó el registro, completó la ficha técnica y activó el equipo.'
              : 'El técnico revisó el registro, ajustó algunos datos y activó el equipo.'}
        </p>
      )
    case 'rechazo':
    case 'baja':
      return <Texto nombre="Motivo">{evento.motivo}</Texto>
    case 'servicio':
      return evento.servicio ? <DetalleServicio evento={evento} servicio={evento.servicio} /> : null
    case 'cambio_componente':
      return evento.cambio ? <DetalleCambio evento={evento} cambio={evento.cambio} /> : null
    case 'correccion':
      return evento.correccion ? <DetalleCorreccion correccion={evento.correccion} porId={porId} /> : null
    default:
      return null
  }
}

/** Un texto con su nombre encima. Los vacíos no se muestran. */
function Texto({ nombre, children }: { nombre: string; children: string | null | undefined }) {
  if (!children) return null
  return (
    <div className="mt-3 max-w-prose">
      <p className="text-sm text-secundario">{nombre}</p>
      <p className="whitespace-pre-line break-words">{children}</p>
    </div>
  )
}

function DetalleServicio({ evento, servicio }: { evento: EventoHistorial; servicio: Servicio }) {
  const { equipo, esAdmin, partes } = useLinea()
  const numero = numeroOrden(servicio.numeroOrden)
  return (
    <>
      <Texto nombre="Lo que busca el cliente">{servicio.loQueBuscaCliente}</Texto>
      {/* Solo las etapas registradas: las que faltan se ven en el recorrido, arriba en la ficha. */}
      <ol aria-label={`Etapas del servicio N.º ${numero}`} className="mt-5 max-w-prose space-y-5">
        {servicio.etapas.map((etapa) => (
          <EtapaDelServicio key={etapa.etapa} servicio={servicio} etapa={etapa} />
        ))}
      </ol>
      <Evidencias servicio={servicio} />
      <AccionesDeServicio servicio={servicio} esAdmin={esAdmin} />
      {esAdmin && partes && (
        <ParteInternaDelEvento equipo={equipo} eventoId={evento.id} evento={`Servicio N.º ${numero}`} parte={partes.get(evento.id)} />
      )}
    </>
  )
}

/** El técnico corrige lo registrado en un equipo activo o de baja; un pendiente se ajusta al confirmarlo. */
function useCorregible() {
  const { equipo, esAdmin } = useLinea()
  return esAdmin && (equipo.estado === 'activo' || equipo.estado === 'de_baja') ? rutaFicha(equipo) : null
}

function EnlaceCorregir({ a, children }: { a: string; children: string }) {
  return (
    <Link to={a} className="mt-2 inline-flex min-h-11 items-center font-semibold underline underline-offset-4">
      {children}
    </Link>
  )
}

/** Una etapa con su fecha y todo lo que se escribió en ella. */
function EtapaDelServicio({ servicio, etapa }: { servicio: Servicio; etapa: Servicio['etapas'][number] }) {
  const ficha = useCorregible()
  return (
    <li>
      <h4 className="font-semibold">{NOMBRE_ETAPA[etapa.etapa]}</h4>
      <p className="text-sm text-secundario">
        <time dateTime={etapa.fecha}>{fechaHora(etapa.fecha)}</time>
        {etapa.corregida && '. Se corrigió después: la corrección, con su motivo, está en la línea de vida.'}
      </p>
      <Texto nombre="Diagnóstico">{etapa.diagnostico}</Texto>
      <Texto nombre="Solución propuesta">{etapa.solucionPropuesta}</Texto>
      <Texto nombre="Lo que se hizo">{etapa.loQueSeHizo}</Texto>
      <Texto nombre="Por qué se hizo">{etapa.motivo}</Texto>
      <Texto nombre="Observación">{etapa.observacion}</Texto>
      {ficha && (
        <EnlaceCorregir a={`${ficha}/servicios/${servicio.id}/etapas/${etapa.etapa}/corregir`}>{`Corregir ${NOMBRE_ETAPA[etapa.etapa]}`}</EnlaceCorregir>
      )}
    </li>
  )
}

function Evidencias({ servicio }: { servicio: Servicio }) {
  return (
    <div className="mt-6">
      <h4 className="font-semibold">Evidencias</h4>
      {servicio.evidencias.length === 0 ? (
        <p className="mt-1 text-secundario">Este servicio no tiene evidencias.</p>
      ) : (
        <ul className="mt-2 grid gap-3">
          {servicio.evidencias.map((evidencia) => (
            <ElementoEvidencia key={evidencia.id} evidencia={evidencia} />
          ))}
        </ul>
      )}
    </div>
  )
}

const esImagen = (evidencia: Evidencia) => evidencia.tipoContenido === 'image/jpeg' || evidencia.tipoContenido === 'image/png'

function ElementoEvidencia({ evidencia }: { evidencia: Evidencia }) {
  const [viendo, setViendo] = useState(false)
  const [descargando, setDescargando] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const descripcion = evidencia.descripcion ?? NOMBRE_EVIDENCIA[evidencia.tipo]

  async function descargar() {
    if (descargando) return
    setDescargando(true)
    setError(null)
    try {
      guardarArchivo(await pedirArchivo(rutaEvidencia(evidencia.id)), `evidencia-${evidencia.id}`)
    } catch (fallo) {
      if (!(fallo instanceof SesionTerminada)) {
        setError('No se descargó la evidencia. Revisa tu conexión y vuelve a intentarlo.')
      }
    } finally {
      setDescargando(false)
    }
  }

  return (
    <li className="rounded-md border border-borde/50 p-4">
      <p className="break-words">{descripcion}</p>
      <p className="text-sm text-secundario">
        {NOMBRE_EVIDENCIA[evidencia.tipo]}, {tamanoArchivo(evidencia.tamano)}. Subida el{' '}
        <time dateTime={evidencia.fecha}>{fechaHora(evidencia.fecha)}</time>.
      </p>
      <div className="mt-3 flex flex-wrap gap-3">
        {esImagen(evidencia) && (
          <Boton variante="secundario" aria-expanded={viendo} onClick={() => setViendo((valor) => !valor)}>
            {viendo ? 'Ocultar imagen' : 'Ver imagen'}
          </Boton>
        )}
        <Boton variante="secundario" ocupado={descargando} textoOcupado="Descargando…" onClick={() => void descargar()}>
          Descargar
        </Boton>
      </div>
      <Aviso>{error}</Aviso>
      {viendo && <VistaEvidencia evidencia={evidencia} descripcion={descripcion} />}
    </li>
  )
}

function VistaEvidencia({ evidencia, descripcion }: { evidencia: Evidencia; descripcion: string }) {
  const archivo = useArchivo(rutaEvidencia(evidencia.id))
  return (
    <div className="mt-3">
      <ImagenProtegida
        archivo={archivo}
        alt={descripcion}
        cargando="Cargando la imagen…"
        fallo="No se pudo cargar la imagen. Vuelve a intentarlo."
        className="max-h-80 w-auto max-w-full rounded-md"
      />
    </div>
  )
}

/** Un cambio hecho en otro equipo que se llevó una pieza de este o le dejó una. Se corrige desde el otro. */
function PiezaMovida({ cambio, salio }: { cambio: CambioComponente; salio: boolean }) {
  return (
    <>
      <p className="mt-1">
        {cambio.componente}. {salio ? 'Pasó a' : 'Vino de'}{' '}
        <Link to={rutaFicha({ codigoQr: cambio.equipoCodigo })} className="font-mono underline underline-offset-4">
          {cambio.equipoCodigo}
        </Link>{' '}
        en el servicio N.º {numeroOrden(cambio.numeroOrden)} de ese equipo.
      </p>
      <Texto nombre="Pieza">{salio ? cambio.despues : cambio.antes}</Texto>
    </>
  )
}

function DetalleCambio({ evento, cambio }: { evento: EventoHistorial; cambio: CambioComponente }) {
  const { equipo } = useLinea()
  const ficha = useCorregible()
  if (cambio.equipoCodigo !== equipo.codigoQr) {
    return <PiezaMovida cambio={cambio} salio={cambio.equipoOrigenCodigo === equipo.codigoQr} />
  }
  return (
    <>
      <p className="mt-1">
        {cambio.componente} ({cambio.clase === 'hardware' ? 'hardware' : 'software'}), en el servicio N.º{' '}
        {numeroOrden(cambio.numeroOrden)}.
        {cambio.corregido && ' Se corrigió después: la corrección está en la línea de vida.'}
      </p>
      <Texto nombre="Antes">{cambio.antes}</Texto>
      <Texto nombre="Después">{cambio.despues}</Texto>
      <Texto nombre="Ficha actualizada">{cambio.campoFicha ? nombreCampo(cambio.campoFicha) : null}</Texto>
      <Texto nombre="La pieza salió de">{cambio.equipoOrigenCodigo}</Texto>
      <Texto nombre="La pieza fue a">{cambio.equipoDestinoCodigo}</Texto>
      {ficha && <EnlaceCorregir a={`${ficha}/cambios/${evento.id}/corregir`}>Corregir este cambio</EnlaceCorregir>}
    </>
  )
}

const esObjeto = (valor: unknown): valor is Record<string, unknown> =>
  typeof valor === 'object' && valor !== null && !Array.isArray(valor)

/** Los campos que cambió una corrección. Las del equipo traen dos secciones; las de un evento, los campos directos. */
function camposCorregidos(correccion: Correccion): { clave: string; antes: unknown; ahora: unknown }[] {
  function campos(antes: unknown, ahora: unknown) {
    if (!esObjeto(ahora)) return []
    const previo = esObjeto(antes) ? antes : {}
    return Object.entries(ahora)
      .filter(([clave]) => clave !== 'etapa')
      .map(([clave, valor]) => ({ clave, antes: previo[clave], ahora: valor }))
      .filter(({ antes: a, ahora: b }) => JSON.stringify(a) !== JSON.stringify(b))
  }
  if (correccion.objetivo === 'equipo') {
    const anterior = esObjeto(correccion.versionAnterior) ? correccion.versionAnterior : {}
    return esObjeto(correccion.versionNueva)
      ? Object.entries(correccion.versionNueva).flatMap(([seccion, nueva]) => campos(anterior[seccion], nueva))
      : []
  }
  return campos(correccion.versionAnterior, correccion.versionNueva)
}

/** Poner o cambiar la foto se guarda como una corrección de la ficha, pero no corrige ningún error: lleva su título. */
function tituloDeFoto(correccion: Correccion): string | null {
  const cambios = camposCorregidos(correccion)
  if (correccion.datosPersonales.length > 0 || cambios.length !== 1 || cambios[0]?.clave !== 'fotoAdjuntoId') return null
  return cambios[0].antes == null ? 'Foto agregada' : 'Foto cambiada'
}

/** Qué corrige: "Diagnóstico del servicio N.º 000001" o, en el resumen de una línea, "Diagnóstico del N.º 000001". */
function queCorrige(correccion: Correccion, porId: Map<string, EventoHistorial>, corto = false): string {
  const del = corto ? 'del N.º' : 'del servicio N.º'
  if (correccion.objetivo === 'equipo') return 'Datos del equipo'
  const nueva = correccion.versionNueva
  const etapa = esObjeto(nueva) && typeof nueva.etapa === 'string' && nueva.etapa in NOMBRE_ETAPA
    ? NOMBRE_ETAPA[nueva.etapa as keyof typeof NOMBRE_ETAPA]
    : null
  const corregido = correccion.eventoCorregidoId ? porId.get(correccion.eventoCorregidoId) : undefined
  if (corregido?.servicio) return `${etapa ?? 'Datos'} ${del} ${numeroOrden(corregido.servicio.numeroOrden)}`
  if (corregido?.cambio) return `Cambio de ${corregido.cambio.componente} ${del} ${numeroOrden(corregido.cambio.numeroOrden)}`
  return 'Un evento anterior'
}

function DetalleCorreccion({ correccion, porId }: { correccion: Correccion; porId: Map<string, EventoHistorial> }) {
  if (tituloDeFoto(correccion)) return <p className="mt-1">{correccion.motivo}</p>
  const cambios = camposCorregidos(correccion)
  return (
    <>
      <Texto nombre="Qué corrige">{queCorrige(correccion, porId)}</Texto>
      <Texto nombre="Motivo">{correccion.motivo}</Texto>
      {(cambios.length > 0 || correccion.datosPersonales.length > 0) && (
        <dl className="mt-3 grid max-w-prose gap-3">
          {cambios.map(({ clave, antes, ahora }) => (
            <CampoCorregido key={clave} nombre={nombreCampo(clave)} antes={valorCampo(clave, antes)} ahora={valorCampo(clave, ahora)} />
          ))}
          {correccion.datosPersonales.map((dato) => (
            <CampoCorregido
              key={`personal-${dato.campo}`}
              nombre={nombreCampo(dato.campo)}
              antes={dato.valorAnterior ?? '(vacío)'}
              ahora={dato.valorNuevo ?? '(vacío)'}
            />
          ))}
        </dl>
      )}
    </>
  )
}

const CampoCorregido = CampoComparado
