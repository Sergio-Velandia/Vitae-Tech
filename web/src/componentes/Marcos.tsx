import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Link, Outlet, useLocation, useNavigate, useNavigation } from 'react-router'
import { ErrorSinConexion } from '../api/errores.ts'
import { CargaEnPagina } from '../arranque/EnPagina.tsx'
import { ESPERA_CARGA_MS } from '../arranque/Pantallas.tsx'
import { BotonArranque, RecuadroArranque } from '../arranque/RecuadroArranque.tsx'
import { useSesion, useUsuario } from '../sesion/contexto.ts'
import { BotonTema } from '../tema/BotonTema.tsx'
import { NombreMarca } from './NombreMarca.tsx'
import { Pie, PieCompleto } from './Pie.tsx'
import { Placa } from './Placa.tsx'

/** Al cambiar de ruta, el foco va al título de la nueva página (no en la primera carga). */
function useEnfoqueAlNavegar() {
  const { pathname } = useLocation()
  const contenido = useRef<HTMLElement>(null)
  const rutaAnterior = useRef<string | null>(null)
  useEffect(() => {
    const anterior = rutaAnterior.current
    rutaAnterior.current = pathname
    if (anterior === null || anterior === pathname) return
    const destino = contenido.current?.querySelector<HTMLElement>('h1') ?? contenido.current
    destino?.focus()
  }, [pathname])
  return contenido
}

/** La línea con el punto, como en la línea de vida: marca en qué sección se está. */
function Punto() {
  return (
    <span aria-hidden className="absolute inset-x-0 bottom-1.5 h-1 bg-acento">
      <span className="absolute -top-1 left-1/2 size-3 -translate-x-1/2 rounded-[3px] bg-acento" />
    </span>
  )
}

/** La barra de arriba, la misma con sesión y sin ella. */
function Encabezado({ children }: { children: ReactNode }) {
  return (
    <header className="barra-azul bg-panel text-texto">
      <SaltarAlContenido />
      {children}
    </header>
  )
}

function Marca() {
  return (
    <Link to="/" className="inline-flex min-h-11 items-center gap-2.5 max-[359px]:gap-2">
      <Placa grande>VT</Placa>
      <NombreMarca />
    </Link>
  )
}

function SaltarAlContenido() {
  return (
    <a
      href="#contenido"
      className="absolute top-2 left-2 z-10 -translate-y-20 rounded-md bg-acento px-4 py-3 font-semibold text-sobre-acento focus:translate-y-0"
    >
      Saltar al contenido
    </a>
  )
}

function Contenido({ children, className }: { children: ReactNode; className: string }) {
  const ref = useEnfoqueAlNavegar()
  return (
    <main id="contenido" ref={ref} tabIndex={-1} className={`outline-none ${className}`}>
      {children}
    </main>
  )
}

/** Queda marcado en su página y en todo lo que cuelga de ella o de `tambien`. */
function EnlaceMenu({ a, tambien, children }: { a: string; tambien?: string; children: string }) {
  const { pathname } = useLocation()
  const actual = [a, tambien].some((ruta) => ruta && (pathname === ruta || pathname.startsWith(`${ruta}/`)))
  return (
    <Link
      to={a}
      aria-current={actual ? 'page' : undefined}
      className="relative inline-flex min-h-12 min-w-11 items-center pb-2 text-secundario hover:text-texto aria-[current=page]:font-semibold aria-[current=page]:text-texto sm:pb-0"
    >
      {children}
      {actual && <Punto />}
    </Link>
  )
}

/** El enlace de la invitación abierta, mientras se lee la política y se vuelve. Vive solo en la memoria de esta pestaña: en el
 *  historial o en el almacenamiento del navegador, otra persona podría usarlo. */
export interface EnlaceAbierto {
  enlace: string
  guardarEnlace: (enlace: string) => void
}

/** Páginas públicas: iniciar sesión, definir la contraseña de una invitación y la privacidad. */
export function MarcoPublico() {
  const [enlace, guardarEnlace] = useState('')
  return (
    <div className="flex min-h-[calc(100dvh-var(--alto-aviso))] flex-col">
      <Encabezado>
        <div className="mx-auto flex min-h-12 max-w-6xl items-stretch justify-between px-4 sm:min-h-14 sm:px-6">
          <Marca />
          <span className="flex items-center">
            <BotonTema />
          </span>
        </div>
      </Encabezado>
      <Contenido className="mx-auto w-full max-w-6xl flex-1 px-4 pt-6 pb-16 sm:px-6 sm:pt-10">
        <Outlet context={{ enlace, guardarEnlace } satisfies EnlaceAbierto} />
      </Contenido>
      <PieCompleto />
    </div>
  )
}

/** Cerrar la sesión desde el encabezado, y el recuadro del sistema si no se pudo. */
function useCierre() {
  const { salir } = useSesion()
  const navegar = useNavigate()
  const [saliendo, setSaliendo] = useState(false)
  const [falloAlSalir, setFalloAlSalir] = useState<'sin-conexion' | 'sistema' | null>(null)

  async function cerrar() {
    if (saliendo) return
    setSaliendo(true)
    setFalloAlSalir(null)
    try {
      await salir()
      navegar('/entrar', { replace: true })
    } catch (error) {
      setFalloAlSalir(error instanceof ErrorSinConexion ? 'sin-conexion' : 'sistema')
      setSaliendo(false)
    }
  }

  return {
    boton: (
      <button
        type="button"
        onClick={() => void cerrar()}
        className="inline-flex min-h-11 items-center px-2 text-sm text-secundario max-[359px]:px-0 underline-offset-4 hover:text-texto hover:underline"
      >
        {saliendo ? 'Cerrando sesión…' : 'Cerrar sesión'}
      </button>
    ),
    fallo: falloAlSalir && (
      <div className="mx-auto w-full max-w-6xl px-4 pt-4 sm:px-6">
        <RecuadroArranque
          nivel={2}
          rol="alert"
          titulo="No se pudo cerrar la sesión"
          acciones={<BotonArranque alPulsar={() => void cerrar()}>Cerrar sesión otra vez</BotonArranque>}
        >
          <p>
            {falloAlSalir === 'sin-conexion'
              ? 'No hubo respuesta del servidor y tu sesión sigue abierta. Revisa tu conexión y vuelve a intentarlo.'
              : 'El sistema tuvo un error y tu sesión sigue abierta. Vuelve a intentarlo en un momento.'}
          </p>
        </RecuadroArranque>
      </div>
    ),
  }
}

/** Con sesión pero sin autorización: solo el tema y cerrar la sesión, porque no hay a dónde navegar. */
export function MarcoAutorizacion({ children }: { children: ReactNode }) {
  const cierre = useCierre()
  return (
    <div className="flex min-h-[calc(100dvh-var(--alto-aviso))] flex-col">
      <Encabezado>
        <div className="mx-auto flex min-h-12 max-w-6xl items-stretch justify-between px-4 sm:min-h-14 sm:px-6">
          <Marca />
          <span className="flex items-center gap-2">
            <BotonTema />
            {cierre.boton}
          </span>
        </div>
      </Encabezado>
      {cierre.fallo}
      <Contenido className="mx-auto w-full max-w-6xl flex-1 px-4 pt-8 pb-16 sm:px-6">{children}</Contenido>
      <Pie />
    </div>
  )
}

/**
 * La página actual. Si la siguiente tarda en descargarse, la carga ocupa su lugar; la actual queda oculta y no se pierde, por si la
 * descarga falla.
 */
function Paginas() {
  const descargando = useNavigation().state === 'loading'
  const [tarda, setTarda] = useState(false)
  useEffect(() => {
    const temporizador = descargando ? setTimeout(() => setTarda(true), ESPERA_CARGA_MS) : undefined
    return () => {
      clearTimeout(temporizador)
      setTarda(false)
    }
  }, [descargando])
  return (
    <>
      {tarda && <CargaEnPagina texto="Abriendo la página" />}
      <div hidden={tarda}>
        <Outlet />
      </div>
    </>
  )
}

/** Páginas con sesión: encabezado con la navegación, el tema y el cierre de sesión. */
export function MarcoApp() {
  const usuario = useUsuario()
  const cierre = useCierre()
  return (
    <div className="flex min-h-[calc(100dvh-var(--alto-aviso))] flex-col">
      <Encabezado>
        <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-1 px-4 max-[359px]:px-3 max-sm:pt-1 sm:gap-x-3 md:gap-x-8 sm:min-h-14 sm:px-6">
          <Marca />
          <nav aria-label="Principal" className="order-last flex w-full gap-6 self-stretch sm:order-none sm:w-auto sm:gap-4 md:gap-6">
            {usuario.rol === 'admin' && <EnlaceMenu a="/panel">Panel</EnlaceMenu>}
            {/* La cola "Por revisar" también es una lista de equipos. */}
            <EnlaceMenu a="/equipos" tambien="/revision">
              Equipos
            </EnlaceMenu>
            {usuario.rol === 'admin' && <EnlaceMenu a="/administracion">Administración</EnlaceMenu>}
          </nav>
          <div className="ml-auto flex items-center gap-2 max-[359px]:gap-0">
            <span className="hidden text-sm text-secundario lg:inline">{usuario.nombre}</span>
            <BotonTema />
            {cierre.boton}
          </div>
        </div>
      </Encabezado>
      {cierre.fallo}
      <Contenido className="mx-auto w-full max-w-6xl flex-1 px-4 pt-8 pb-16 sm:px-6">
        <Paginas />
      </Contenido>
      <Pie />
    </div>
  )
}

/** La columna de los formularios y las páginas de detalle, centrada en la pantalla. */
export function Columna() {
  return (
    <div className="mx-auto w-full max-w-3xl">
      <Outlet />
    </div>
  )
}

/** Título de página: recibe el foco al navegar, para que el lector de pantalla anuncie dónde se está. */
export function TituloPagina({ children }: { children: ReactNode }) {
  return (
    <h1 tabIndex={-1} className="text-3xl font-semibold tracking-tight outline-none sm:text-4xl">
      {children}
    </h1>
  )
}
