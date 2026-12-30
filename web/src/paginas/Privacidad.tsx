import { Ban, ChevronDown, ChevronLeft, Database, Eye, Wrench } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router'
import { pedirSinSesion } from '../api/cliente.ts'
import { ErrorApi } from '../api/errores.ts'
import { rutaPrivacidad } from '../api/privacidad.ts'
import type { Privacidad } from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import { BORRAR_MIS_DATOS, ComoPedirBorrado } from '../componentes/ComoPedirBorrado.tsx'
import { EstadoVacio } from '../componentes/EstadoVacio.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { TARJETA } from '../componentes/tarjeta.ts'
import { TextoLegal } from '../componentes/TextoLegal.tsx'
import { fecha } from '../utilidades/formato.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'
import { lineaDeLectura, partirPolitica, seccionALaVista, type SeccionPolitica } from './politica.ts'

/** Pública: la lee también quien no tiene cuenta. Con ?version=, la que autorizó alguien, con el aviso que leyó. */
export function PaginaPrivacidad() {
  useTitulo('Privacidad')
  const [parametros] = useSearchParams()
  const pedida = Number.parseInt(parametros.get('version') ?? '', 10)
  const anterior = pedida > 0 ? pedida : undefined
  const [consulta, reintentar] = useConsulta<Privacidad>(rutaPrivacidad(anterior), pedirSinSesion)
  return (
    <>
      <Volver />
      <TituloPagina>Privacidad</TituloPagina>
      {consulta.estado === 'cargando' && (
        <div className="mt-4">
          <CargaEnPagina texto="Cargando la política de privacidad" />
        </div>
      )}
      {consulta.estado === 'error' && (
        <div className="mt-4">
          {consulta.error instanceof ErrorApi && consulta.error.status === 404 ? (
            <EstadoVacio titulo="Esa versión no existe">
              <p>Abre «Privacidad» al final de la página para leer la vigente.</p>
            </EstadoVacio>
          ) : (
            <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
          )}
        </div>
      )}
      {consulta.estado === 'lista' && <Politica privacidad={consulta.datos} esAnterior={anterior !== undefined} />}
    </>
  )
}

/** A la página de donde se vino. Quien abrió la política directamente va al inicio. */
function Volver() {
  const navegar = useNavigate()
  function volver() {
    const { idx } = (window.history.state ?? {}) as { idx?: number }
    if (idx) navegar(-1)
    else navegar('/')
  }
  return (
    <button type="button" onClick={volver} className="-ml-1 inline-flex min-h-11 items-center gap-1 pr-2 text-secundario hover:text-texto">
      <ChevronLeft aria-hidden className="size-5" />
      Volver
    </button>
  )
}

const RESUMEN = [
  { Icono: Database, titulo: 'Qué guardamos', texto: 'Nombre, correo y lo que registras' },
  { Icono: Wrench, titulo: 'Para qué', texto: 'Atender y documentar tu equipo' },
  { Icono: Eye, titulo: 'Quién lo ve', texto: 'Tu empresa y el técnico' },
  { Icono: Ban, titulo: 'Qué no hacemos', texto: 'Vender datos ni publicidad' },
]

function Resumen() {
  return (
    <section aria-labelledby="en-resumen" className="mt-8">
      <h2 id="en-resumen" className="text-xl font-semibold">
        En resumen
      </h2>
      <ul className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        {RESUMEN.map(({ Icono, titulo, texto }) => (
          <li key={titulo} className={`p-4 max-sm:flex max-sm:gap-3.5 ${TARJETA}`}>
            <Icono aria-hidden className="size-6 shrink-0 text-acento" />
            <div className="sm:mt-3">
              <p className="font-semibold">{titulo}</p>
              <p className="mt-0.5 text-secundario">{texto}</p>
            </div>
          </li>
        ))}
      </ul>
    </section>
  )
}

/** Cuál sección se está leyendo, para marcarla en el índice. */
function useSeccionActual(ids: string[]) {
  const [actual, setActual] = useState(ids[0])
  const ubicacion = useLocation()
  useEffect(() => {
    // La que se eligió en el índice queda marcada mientras la página siga donde ese enlace la dejó, aunque sea corta y ya se vea la siguiente.
    const elegida = ids.find((id) => id === ubicacion.hash.slice(1))
    let alturaElegida: number | null = null
    let cuadro = 0
    function medir() {
      cuadro = 0
      alturaElegida ??= window.scrollY
      if (elegida && Math.abs(window.scrollY - alturaElegida) < 4) return setActual(elegida)
      const secciones = ids.flatMap((id) => {
        const titulo = document.getElementById(id)
        return titulo ? [{ id, arriba: titulo.getBoundingClientRect().top }] : []
      })
      const restante = window.scrollY > 0 ? document.documentElement.scrollHeight - window.innerHeight - window.scrollY : Infinity
      setActual(seccionALaVista(secciones, lineaDeLectura(window.innerHeight, restante)))
    }
    const pedir = () => {
      cuadro ||= requestAnimationFrame(medir)
    }
    window.addEventListener('scroll', pedir, { passive: true })
    window.addEventListener('resize', pedir)
    pedir()
    return () => {
      cancelAnimationFrame(cuadro)
      window.removeEventListener('scroll', pedir)
      window.removeEventListener('resize', pedir)
    }
  }, [ids, ubicacion])
  return actual
}

/** Al llegar con un ancla (del índice, del pie o de un enlace), la sección sube y su título recibe el foco. */
function useAncla() {
  // Toda la ubicación, no solo el ancla: elegir otra vez la misma sección también sube.
  const ubicacion = useLocation()
  useEffect(() => {
    if (!ubicacion.hash) return
    const titulo = document.getElementById(ubicacion.hash.slice(1))
    titulo?.scrollIntoView()
    titulo?.focus({ preventScroll: true })
  }, [ubicacion])
}

function Politica({ privacidad, esAnterior }: { privacidad: Privacidad; esAnterior: boolean }) {
  const { notas, introduccion, secciones } = useMemo(() => partirPolitica(privacidad.politica), [privacidad.politica])
  const ids = useMemo(() => [...secciones.map((s) => s.id), BORRAR_MIS_DATOS], [secciones])
  const actual = useSeccionActual(ids)
  useAncla()
  return (
    <>
      <p className="mt-2 max-w-prose text-secundario">
        Versión {privacidad.version}, publicada el {fecha(privacidad.publicadoEn)}. {notas.join(' ')}
      </p>
      {/* El resumen describe la versión vigente, no una anterior. */}
      {!esAnterior && <Resumen />}
      <IndicePequeno secciones={secciones} actual={actual} />
      <div className="mt-8 gap-x-12 lg:mt-10 lg:grid lg:grid-cols-[15rem_minmax(0,1fr)]">
        <aside className="sticky top-[calc(1rem+var(--alto-aviso))] hidden max-h-[calc(100dvh-2rem-var(--alto-aviso))] flex-col gap-5 self-start lg:flex">
          <nav aria-label="En esta página" className="flex min-h-0 flex-col">
            <p aria-hidden className="mb-2 font-semibold">
              En esta página
            </p>
            <Indice secciones={secciones} actual={actual} />
          </nav>
          <div className="shrink-0 rounded-md border border-acento bg-panel p-4">
            <p className="font-semibold">¿Quieres borrar tus datos?</p>
            <p className="mt-0.5 text-secundario">Sin cuenta también puedes.</p>
            <EnlaceAlBorrado className="mt-3 inline-flex min-h-11 items-center rounded-md border border-acento px-4 font-semibold hover:bg-acento hover:text-sobre-acento">
              Cómo pedirlo
            </EnlaceAlBorrado>
          </div>
        </aside>
        <div className="min-w-0 divide-y divide-borde/40">
          {introduccion && (
            <div className="pb-6">
              <TextoLegal nivel={3}>{introduccion}</TextoLegal>
            </div>
          )}
          {esAnterior && (
            <section aria-labelledby="aviso-corto" className="py-6">
              <h2 id="aviso-corto" className="mb-3 text-xl font-semibold">
                Aviso corto
              </h2>
              <TextoLegal nivel={3}>{privacidad.aviso}</TextoLegal>
            </section>
          )}
          {secciones.map((seccion) => (
            <section key={seccion.id} aria-labelledby={seccion.id} className="py-6">
              <h2 id={seccion.id} tabIndex={-1} className="mb-3 text-xl font-semibold outline-none">
                {seccion.titulo}
              </h2>
              <TextoLegal nivel={3}>{seccion.texto}</TextoLegal>
            </section>
          ))}
          <div className="py-6">
            <ComoPedirBorrado privacidad={privacidad} />
          </div>
        </div>
      </div>
    </>
  )
}

function EnlaceAlBorrado({ className, children }: { className: string; children: string }) {
  const { search } = useLocation()
  return (
    <Link to={{ search, hash: BORRAR_MIS_DATOS }} replace className={className}>
      {children}
    </Link>
  )
}

interface PropsIndice {
  secciones: SeccionPolitica[]
  actual: string | undefined
  alElegir?: () => void
}

/** Los enlaces reemplazan la entrada del historial: «Volver» sale de la política, no recorre sus secciones. */
function Indice({ secciones, actual, alElegir }: PropsIndice) {
  const { search } = useLocation()
  return (
    <ol className="min-h-0 overflow-y-auto">
      {secciones.map(({ id, corto }) => (
        <li key={id}>
          <Link
            to={{ search, hash: id }}
            replace
            onClick={alElegir}
            aria-current={actual === id ? 'location' : undefined}
            className="flex min-h-11 items-center border-l-2 border-borde/50 pl-4 text-secundario hover:text-texto aria-[current=location]:border-acento aria-[current=location]:font-semibold aria-[current=location]:text-texto"
          >
            {corto}
          </Link>
        </li>
      ))}
    </ol>
  )
}

/** En el celular, una barra que se queda arriba: el índice se abre al tocarlo y el borrado siempre está a la vista. */
function IndicePequeno({ secciones, actual }: PropsIndice) {
  const desplegable = useRef<HTMLDetailsElement>(null)
  const cerrar = () => desplegable.current?.removeAttribute('open')
  useEffect(() => {
    const caja = desplegable.current
    function alTeclear(evento: KeyboardEvent) {
      if (evento.key !== 'Escape' || !caja?.open) return
      caja.open = false
      caja.querySelector('summary')?.focus()
    }
    caja?.addEventListener('keydown', alTeclear)
    return () => caja?.removeEventListener('keydown', alTeclear)
  }, [])
  return (
    <div className="sticky top-(--alto-aviso) z-10 -mx-4 mt-6 flex items-start justify-between gap-3 border-y border-borde/50 bg-fondo px-4 sm:-mx-6 sm:px-6 lg:hidden">
      <details ref={desplegable} className="group">
        <summary className="inline-flex min-h-12 cursor-pointer list-none items-center gap-1.5 font-semibold [&::-webkit-details-marker]:hidden">
          En esta página
          <ChevronDown aria-hidden className="size-5 group-open:rotate-180" />
        </summary>
        <nav
          aria-label="En esta página"
          className="absolute inset-x-0 top-full max-h-[70dvh] overflow-y-auto border-b border-borde bg-panel px-4 py-3 sm:px-6"
        >
          <Indice secciones={secciones} actual={actual} alElegir={cerrar} />
        </nav>
      </details>
      <EnlaceAlBorrado className="inline-flex min-h-12 items-center text-right font-semibold underline underline-offset-4">Borrar mis datos</EnlaceAlBorrado>
    </div>
  )
}
