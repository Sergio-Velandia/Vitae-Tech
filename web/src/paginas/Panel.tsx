import { CalendarClock, Clock, Plus, Wrench, type LucideIcon } from 'lucide-react'
import { useId, type ReactNode } from 'react'
import { Link, useNavigate } from 'react-router'
import { rutaFicha, rutaLista } from '../api/equipos.ts'
import type { Equipo, ListaPaginada } from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import { BuscadorEquipos } from '../componentes/BuscadorEquipos.tsx'
import { EnlaceBoton } from '../componentes/Boton.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { Placa } from '../componentes/Placa.tsx'
import { RecorridoServicio } from '../componentes/RecorridoServicio.tsx'
import { TARJETA } from '../componentes/tarjeta.ts'
import { cuantoLleva, fecha, SIGUIENTE_ETAPA, textoUltimoServicio } from '../utilidades/formato.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'

/** Cuántos equipos muestra cada lista del panel; el resto está en su lista completa. */
const EN_PANEL = 5

/** /panel: la página de inicio del técnico, con lo que espera por él. Para el cliente no existe. */
export function PaginaPanel() {
  useTitulo('Panel')
  const navegar = useNavigate()
  return (
    <>
      <div className="flex flex-wrap items-end justify-between gap-4">
        <TituloPagina>Panel</TituloPagina>
        {/* Con borde: aquí el relleno es de la acción de cada tarjeta. En la lista de equipos sigue siendo el principal. */}
        <EnlaceBoton a="/equipos/nuevo" variante="secundario">
          <Plus aria-hidden className="size-5" />
          Registrar equipo
        </EnlaceBoton>
      </div>
      <BuscadorEquipos
        alBuscar={(texto) => navegar(texto ? `/equipos?${new URLSearchParams({ buscar: texto }).toString()}` : '/equipos')}
      />
      <div className="mt-10 grid items-start gap-x-8 gap-y-10 lg:grid-cols-3">
        <ListaDelPanel
          titulo="Por revisar"
          icono={Clock}
          urgente
          ruta={rutaLista({ estado: 'pendiente', tamano: EN_PANEL })}
          completa="/revision"
          vacia="Ningún registro de cliente espera tu revisión."
          detalle={(equipo) => `Lo registraron el ${fecha(equipo.enLaEmpresaDesde)}.`}
          // La ficha de un pendiente empieza por confirmarlo o rechazarlo.
          accion={(equipo) => ({ a: rutaFicha(equipo), texto: 'Revisar registro' })}
        />
        <ListaDelPanel
          titulo="Servicios en curso"
          icono={Wrench}
          ruta={rutaLista({ atencion: 'en_curso', tamano: EN_PANEL })}
          completa="/equipos?atencion=en_curso"
          vacia="No hay servicios abiertos."
          detalle={detalleEnCurso}
          accion={(equipo) => {
            const siguiente = equipo.ultimoServicio && SIGUIENTE_ETAPA[equipo.ultimoServicio.etapa]
            return siguiente ? { a: `${rutaFicha(equipo)}/servicio/etapa`, texto: siguiente.boton } : null
          }}
        />
        <ListaDelPanel
          titulo="Más de seis meses sin servicio"
          icono={CalendarClock}
          ruta={rutaLista({ atencion: 'sin_servicio', tamano: EN_PANEL })}
          completa="/equipos?atencion=sin_servicio"
          vacia="Todos los equipos activos tuvieron servicio o se registraron en los últimos seis meses."
          detalle={textoUltimoServicio}
          accion={(equipo) => ({ a: `${rutaFicha(equipo)}/servicio`, texto: 'Abrir servicio' })}
        />
      </div>
    </>
  )
}

function detalleEnCurso({ ultimoServicio }: Equipo) {
  if (!ultimoServicio) return null
  return (
    <>
      <RecorridoServicio etapa={ultimoServicio.etapa} className="mt-2 mb-1 max-w-md" />
      <p>{cuantoLleva(ultimoServicio.fecha)}.</p>
    </>
  )
}

interface PropsLista {
  titulo: string
  icono: LucideIcon
  ruta: string
  completa: string
  vacia: string
  detalle: (equipo: Equipo) => ReactNode
  accion?: (equipo: Equipo) => { a: string; texto: string } | null
  /** Espera una decisión del técnico: si tiene equipos, se destaca con el acento. */
  urgente?: boolean
}

/** Cada lista carga y falla por su cuenta: si una no responde, las otras dos siguen sirviendo. */
function ListaDelPanel({ titulo, icono: Icono, ruta, completa, vacia, detalle, accion, urgente = false }: PropsLista) {
  const id = useId()
  const [consulta, reintentar] = useConsulta<ListaPaginada<Equipo>>(ruta)
  const total = consulta.estado === 'lista' ? consulta.datos.total : 0
  const resaltada = urgente && total > 0
  return (
    <section aria-labelledby={id} className="min-w-0">
      {/* En una sola columna el título se queda arriba mientras se recorre su lista: siempre se sabe en cuál se está. */}
      <div
        className={`flex min-h-12 items-center gap-2.5 bg-fondo py-2 pl-3 max-lg:sticky max-lg:top-(--alto-aviso) max-lg:z-10 ${resaltada ? 'border-l-6 border-acento' : 'border-l-2 border-borde'}`}
      >
        <Icono aria-hidden className={`shrink-0 ${resaltada ? 'size-6 text-acento' : 'size-5 text-secundario'}`} />
        <h2 id={id} className={`flex flex-1 items-center justify-between gap-2 leading-tight font-semibold ${resaltada ? 'text-xl' : 'sm:text-lg'}`}>
          {titulo}{' '}
          {total > 0 && (
            <span className={`min-w-7 rounded-md px-1.5 py-0.5 text-center text-base ${resaltada ? 'bg-acento text-sobre-acento' : 'border border-borde'}`}>{total}</span>
          )}
        </h2>
      </div>
      <div className="mt-3">
        {consulta.estado === 'cargando' && <CargaEnPagina texto={titulo} />}
        {consulta.estado === 'error' && <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />}
        {consulta.estado === 'lista' && total === 0 && <p className="px-3 text-secundario">{vacia}</p>}
        {consulta.estado === 'lista' && total > 0 && (
          <>
            <ul className="grid gap-3 sm:grid-cols-2 lg:grid-cols-1">
              {consulta.datos.elementos.map((equipo) => (
                <TarjetaDelPanel key={equipo.id} equipo={equipo} detalle={detalle(equipo)} accion={accion?.(equipo) ?? null} />
              ))}
            </ul>
            {total > consulta.datos.elementos.length && (
              <Link to={completa} className="mt-2 inline-flex min-h-11 items-center px-3 font-semibold underline underline-offset-4">
                Ver los {total}
                <span className="sr-only">: {titulo}</span>
              </Link>
            )}
          </>
        )}
      </div>
    </section>
  )
}

interface PropsTarjeta {
  equipo: Equipo
  detalle: ReactNode
  accion: { a: string; texto: string } | null
}

/** El nombre abre la ficha desde cualquier punto de la tarjeta; el botón, encima, lleva a lo que sigue. */
function TarjetaDelPanel({ equipo, detalle, accion }: PropsTarjeta) {
  return (
    <li className={`relative flex flex-col items-start p-4 hover:border-texto ${TARJETA}`}>
      <Placa>{equipo.codigoQr}</Placa>
      <Link
        to={rutaFicha(equipo)}
        className="mt-1 flex min-h-11 w-full scroll-mt-20 items-center text-lg leading-tight font-semibold break-words after:absolute after:inset-0"
      >
        <span className="min-w-0">
          {equipo.marca} {equipo.modelo} <span className="sr-only">, {equipo.codigoQr}</span>
        </span>
      </Link>
      <p className="text-sm text-secundario">{equipo.empresaNombre}</p>
      <div className="mt-1 w-full text-sm">{detalle}</div>
      {accion && (
        <EnlaceBoton a={accion.a} className="relative mt-3 w-full scroll-mt-20 sm:w-auto">
          <span>
            {accion.texto} <span className="sr-only">de {equipo.codigoQr}</span>
          </span>
        </EnlaceBoton>
      )}
    </li>
  )
}
