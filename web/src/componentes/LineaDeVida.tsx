// La línea de vida del equipo: todos sus eventos en el tiempo (alta, servicios, cambios de componente, correcciones,
// baja). Las etapas de un servicio (Ingreso, Diagnóstico, Tratamiento, Entrega) son otro nivel: solo el servicio en
// curso las despliega; los entregados las muestran si la persona lo pide.
import { Check, ChevronDown, Circle, CircleDot } from 'lucide-react'
import { createContext, use, useEffect, useId, useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { SesionTerminada } from '../api/errores.ts'
import { pedir, pedirArchivo } from '../api/cliente.ts'
import { obtenerHistorial, rutaEvidencia, rutaFicha, rutaPartesInternas, TAMANO_HISTORIAL } from '../api/equipos.ts'
import type {
  CambioComponente,
  Correccion,
  Equipo,
  Etapa,
  EtapaServicio,
  EventoHistorial,
  Evidencia,
  ListaPaginada,
  ParteInterna,
  Servicio,
} from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import {
  anclaDeServicio,
  ETAPAS,
  fechaHora,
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
  const [primera, reintentar] = useConsulta<ListaPaginada<EventoHistorial>>(
    `/api/equipos/${equipo.id}/historial?pagina=1&tamano=${TAMANO_HISTORIAL}`,
  )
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
      <p className="mt-1 text-secundario">Todo lo que le ha pasado al equipo, del registro a hoy.</p>
      {partes === 'error' && (
        <div className="mt-3 max-w-prose">
          <Aviso>No se cargó la parte interna de los eventos. Recarga la página para intentarlo de nuevo.</Aviso>
        </div>
      )}
      <div className="mt-6">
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
  const eventos = [...primera.elementos, ...mas.eventos]
  const porId = new Map(eventos.map((evento) => [evento.id, evento]))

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
        {primera.total === 1 ? '1 evento' : `${primera.total} eventos`}, del más antiguo al más reciente.
      </p>
      <ol className="mt-6">
        {eventos.map((evento) => (
          <ElementoLinea key={evento.id} evento={evento} porId={porId} />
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

function ElementoLinea({ evento, porId }: { evento: EventoHistorial; porId: Map<string, EventoHistorial> }) {
  const enCurso = evento.servicio !== null && !evento.servicio.entregado
  return (
    <li className="relative border-l-2 border-borde/60 pb-10 pl-6 last:border-transparent last:pb-0 sm:pl-8">
      <span
        aria-hidden
        className={`absolute top-1 -left-[9px] size-4 rounded-full border-2 ${enCurso ? 'border-acento bg-acento' : 'border-borde bg-fondo'}`}
      />
      <article
        id={evento.servicio ? anclaDeServicio(evento.servicio.numeroOrden) : undefined}
        tabIndex={-1}
        aria-labelledby={`evento-${evento.id}`}
        className="outline-none"
      >
        <p className="text-sm text-secundario">
          <time dateTime={evento.fecha}>{fechaHora(evento.fecha)}</time>
          {/* Lo normal es que lo registre el técnico: solo se dice cuando no. */}
          {evento.rolAutor !== 'admin' && `. Lo registró ${quien(evento.rolAutor)}.`}
        </p>
        <ContenidoEvento evento={evento} porId={porId} />
        <ParteInternaDeOtroEvento evento={evento} />
      </article>
    </li>
  )
}

function TituloEvento({ evento, children }: { evento: EventoHistorial; children: ReactNode }) {
  return (
    <h3 id={`evento-${evento.id}`} tabIndex={-1} className="mt-1 text-lg font-semibold">
      {children}
    </h3>
  )
}

function ContenidoEvento({ evento, porId }: { evento: EventoHistorial; porId: Map<string, EventoHistorial> }) {
  switch (evento.tipo) {
    case 'alta':
      return (
        <>
          <TituloEvento evento={evento}>Alta</TituloEvento>
          <p className="mt-1">Registro del equipo en Vitae Tech.</p>
          <Texto nombre="Qué le pasaba al equipo">{evento.queLePasa}</Texto>
        </>
      )
    case 'confirmacion':
      return (
        <>
          <TituloEvento evento={evento}>Confirmación</TituloEvento>
          <p className="mt-1">
            {evento.versionAnterior == null
              ? 'El técnico revisó el registro y activó el equipo.'
              : esObjeto(evento.versionAnterior) && evento.versionAnterior.ficha === null
                ? 'El técnico revisó el registro, completó la ficha técnica y activó el equipo.'
                : 'El técnico revisó el registro, ajustó algunos datos y activó el equipo.'}
          </p>
        </>
      )
    case 'rechazo':
    case 'baja':
      return (
        <>
          <TituloEvento evento={evento}>{evento.tipo === 'baja' ? 'Baja' : 'Rechazo'}</TituloEvento>
          <Texto nombre="Motivo">{evento.motivo}</Texto>
        </>
      )
    case 'servicio':
      return evento.servicio ? <EventoServicio evento={evento} servicio={evento.servicio} /> : null
    case 'cambio_componente':
      return evento.cambio ? <EventoCambio evento={evento} cambio={evento.cambio} /> : null
    case 'correccion':
      return evento.correccion ? <EventoCorreccion evento={evento} correccion={evento.correccion} porId={porId} /> : null
    default:
      return <TituloEvento evento={evento}>Evento</TituloEvento>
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

function EventoServicio({ evento, servicio }: { evento: EventoHistorial; servicio: Servicio }) {
  const { equipo, esAdmin, partes } = useLinea()
  const [abierto, setAbierto] = useState(false)
  const idEtapas = useId()
  const entrega = servicio.etapas.find((etapa) => etapa.etapa === 'entrega')

  return (
    <>
      <TituloEvento evento={evento}>Servicio N.º {numeroOrden(servicio.numeroOrden)}</TituloEvento>
      <p className="mt-1 font-semibold">
        {servicio.entregado
          ? `Entregado${entrega ? ` el ${fechaHora(entrega.fecha)}` : ''}.`
          : `En curso, en la etapa ${NOMBRE_ETAPA[servicio.etapaActual]}.`}
      </p>
      <Texto nombre="Lo que busca el cliente">{servicio.loQueBuscaCliente}</Texto>

      {servicio.entregado ? (
        <>
          <Boton
            variante="secundario"
            className="mt-4"
            aria-expanded={abierto}
            aria-controls={idEtapas}
            onClick={() => setAbierto((valor) => !valor)}
          >
            {abierto ? 'Ocultar etapas y evidencias' : 'Ver etapas y evidencias'}
          </Boton>
          <div id={idEtapas} hidden={!abierto}>
            {abierto && <DetalleServicio servicio={servicio} />}
          </div>
        </>
      ) : (
        <DetalleServicio servicio={servicio} />
      )}
      <AccionesDeServicio equipo={equipo} servicio={servicio} esAdmin={esAdmin} />
      {esAdmin && partes && (
        <ParteInternaDelEvento
          equipo={equipo}
          eventoId={evento.id}
          evento={`Servicio N.º ${numeroOrden(servicio.numeroOrden)}`}
          parte={partes.get(evento.id)}
        />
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

function DetalleServicio({ servicio }: { servicio: Servicio }) {
  return (
    <>
      <ol
        aria-label={`Etapas del servicio N.º ${numeroOrden(servicio.numeroOrden)}`}
        className="mt-4 max-w-3xl divide-y divide-borde/40 rounded-md border border-borde/50 bg-panel"
      >
        {ETAPAS.map((nombre) => (
          <EtapaDelServicio key={nombre} servicio={servicio} nombre={nombre} />
        ))}
      </ol>
      <Evidencias servicio={servicio} />
    </>
  )
}

const tieneTextos = (e: EtapaServicio) =>
  Boolean(e.diagnostico || e.solucionPropuesta || e.loQueSeHizo || e.motivo || e.observacion)

/**
 * Una etapa en una línea: su nombre y su fecha. La actual va desplegada; las demás se abren si tienen algo que mostrar.
 * En un servicio entregado van todas abiertas: la persona ya pidió verlas.
 */
function EtapaDelServicio({ servicio, nombre }: { servicio: Servicio; nombre: Etapa }) {
  const ficha = useCorregible()
  const id = useId()
  const etapa = servicio.etapas.find((registrada) => registrada.etapa === nombre)
  const actual = !servicio.entregado && servicio.etapaActual === nombre
  const [abierta, setAbierta] = useState(actual || servicio.entregado)
  const Icono = actual ? CircleDot : etapa ? Check : Circle
  const linea = (
    <>
      <Icono aria-hidden className={`size-5 shrink-0 ${actual ? 'text-acento' : 'text-secundario'}`} />
      <span className={`min-w-28 ${etapa ? 'font-semibold' : 'text-secundario'}`}>
        {NOMBRE_ETAPA[nombre]}
        {actual && <span className="sr-only">, etapa actual</span>}
      </span>
      <span className={`text-sm font-normal text-secundario ${etapa ? 'basis-full pl-8 sm:basis-auto sm:pl-0' : ''}`}>
        {etapa ? <time dateTime={etapa.fecha}>{fechaHora(etapa.fecha)}</time> : 'Pendiente'}
      </span>
    </>
  )
  const conDetalle = etapa && (tieneTextos(etapa) || etapa.corregida || ficha)

  return (
    <li aria-current={actual ? 'step' : undefined} className="px-4">
      <h4>
        {conDetalle ? (
          <button
            type="button"
            aria-expanded={abierta}
            aria-controls={id}
            onClick={() => setAbierta((valor) => !valor)}
            className="relative flex min-h-12 w-full flex-wrap items-center gap-x-3 py-2 pr-8 text-left"
          >
            {linea}
            <ChevronDown aria-hidden className={`absolute right-0 size-5 text-secundario ${abierta ? 'rotate-180' : ''}`} />
          </button>
        ) : (
          <span className="flex min-h-12 flex-wrap items-center gap-x-3 py-2">{linea}</span>
        )}
      </h4>
      {conDetalle && (
        <div id={id} hidden={!abierta} className="pb-4 sm:pl-8">
          {etapa.corregida && (
            <p className="text-sm text-secundario">Se corrigió después: la corrección, con su motivo, está en la línea de vida.</p>
          )}
          <Texto nombre="Diagnóstico">{etapa.diagnostico}</Texto>
          <Texto nombre="Solución propuesta">{etapa.solucionPropuesta}</Texto>
          <Texto nombre="Lo que se hizo">{etapa.loQueSeHizo}</Texto>
          <Texto nombre="Por qué se hizo">{etapa.motivo}</Texto>
          <Texto nombre="Observación">{etapa.observacion}</Texto>
          {ficha && (
            <EnlaceCorregir a={`${ficha}/servicios/${servicio.id}/etapas/${nombre}/corregir`}>
              {`Corregir ${NOMBRE_ETAPA[nombre]}`}
            </EnlaceCorregir>
          )}
        </div>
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
function PiezaMovida({ evento, cambio, salio }: { evento: EventoHistorial; cambio: CambioComponente; salio: boolean }) {
  return (
    <>
      <TituloEvento evento={evento}>{salio ? 'Pieza que salió de este equipo' : 'Pieza que llegó de otro equipo'}</TituloEvento>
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

function EventoCambio({ evento, cambio }: { evento: EventoHistorial; cambio: CambioComponente }) {
  const { equipo } = useLinea()
  const ficha = useCorregible()
  if (cambio.equipoCodigo !== equipo.codigoQr) {
    return <PiezaMovida evento={evento} cambio={cambio} salio={cambio.equipoOrigenCodigo === equipo.codigoQr} />
  }
  return (
    <>
      <TituloEvento evento={evento}>Cambio de componente</TituloEvento>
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
function tituloDeFoto(cambios: ReturnType<typeof camposCorregidos>): string | null {
  if (cambios.length !== 1 || cambios[0]?.clave !== 'fotoAdjuntoId') return null
  return cambios[0].antes == null ? 'Foto agregada' : 'Foto cambiada'
}

function queCorrige(correccion: Correccion, porId: Map<string, EventoHistorial>): string {
  if (correccion.objetivo === 'equipo') return 'Corrige los datos del equipo.'
  const nueva = correccion.versionNueva
  const etapa = esObjeto(nueva) && typeof nueva.etapa === 'string' && nueva.etapa in NOMBRE_ETAPA
    ? NOMBRE_ETAPA[nueva.etapa as keyof typeof NOMBRE_ETAPA]
    : null
  const corregido = correccion.eventoCorregidoId ? porId.get(correccion.eventoCorregidoId) : undefined
  if (corregido?.servicio) {
    return `Corrige el servicio N.º ${numeroOrden(corregido.servicio.numeroOrden)}${etapa ? `, etapa ${etapa}` : ''}.`
  }
  if (corregido?.cambio) {
    return `Corrige el cambio de ${corregido.cambio.componente} del servicio N.º ${numeroOrden(corregido.cambio.numeroOrden)}.`
  }
  return 'Corrige un evento anterior.'
}

function EventoCorreccion(props: { evento: EventoHistorial; correccion: Correccion; porId: Map<string, EventoHistorial> }) {
  const { evento, correccion, porId } = props
  const cambios = camposCorregidos(correccion)
  const foto = correccion.datosPersonales.length === 0 ? tituloDeFoto(cambios) : null
  return (
    <>
      <TituloEvento evento={evento}>{foto ?? 'Corrección'}</TituloEvento>
      {!foto && <p className="mt-1">{queCorrige(correccion, porId)}</p>}
      {foto ? <p className="mt-1">{correccion.motivo}</p> : <Texto nombre="Motivo">{correccion.motivo}</Texto>}
      {!foto && (cambios.length > 0 || correccion.datosPersonales.length > 0) && (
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
