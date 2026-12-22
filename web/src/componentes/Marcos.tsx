import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Link, Outlet, useLocation, useNavigate } from 'react-router'
import { ErrorSinConexion } from '../api/errores.ts'
import { BotonArranque, RecuadroArranque } from '../arranque/RecuadroArranque.tsx'
import { useSesion, useUsuario } from '../sesion/contexto.ts'
import { BotonTema } from '../tema/BotonTema.tsx'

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

function Marca() {
  return (
    <Link to="/" className="inline-flex min-h-11 items-center text-lg font-semibold tracking-tight" translate="no">
      Vitae Tech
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
      className="inline-flex min-h-11 min-w-11 items-center border-b-2 border-transparent hover:border-borde aria-[current=page]:border-acento aria-[current=page]:font-semibold"
    >
      {children}
    </Link>
  )
}

/** Páginas sin sesión: iniciar sesión y definir la contraseña de una invitación. */
export function MarcoPublico() {
  return (
    <div className="min-h-dvh">
      <SaltarAlContenido />
      <header className="mx-auto flex max-w-6xl items-center justify-between px-4 pt-3 sm:px-6">
        <Marca />
        <BotonTema />
      </header>
      <Contenido className="mx-auto max-w-6xl px-4 pt-8 pb-16 sm:px-6 sm:pt-16">
        <Outlet />
      </Contenido>
    </div>
  )
}

/** Páginas con sesión: encabezado con la navegación, el tema y el cierre de sesión. */
export function MarcoApp() {
  const usuario = useUsuario()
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

  return (
    <div className="min-h-dvh">
      <SaltarAlContenido />
      <header className="border-b border-borde/40 bg-panel">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-6 gap-y-1 px-4 py-2 sm:px-6">
          <Marca />
          <nav aria-label="Principal" className="order-last flex w-full gap-6 sm:order-none sm:w-auto">
            {usuario.rol === 'admin' && <EnlaceMenu a="/panel">Panel</EnlaceMenu>}
            {/* La cola "Por revisar" también es una lista de equipos. */}
            <EnlaceMenu a="/equipos" tambien="/revision">
              Equipos
            </EnlaceMenu>
            {usuario.rol === 'admin' && <EnlaceMenu a="/administracion">Administración</EnlaceMenu>}
          </nav>
          <div className="ml-auto flex items-center gap-2">
            <span className="hidden text-sm text-secundario md:inline">{usuario.nombre}</span>
            <BotonTema />
            <button
              type="button"
              onClick={() => void cerrar()}
              className="inline-flex min-h-11 items-center px-2 text-sm text-secundario underline-offset-4 hover:text-texto hover:underline"
            >
              {saliendo ? 'Cerrando sesión…' : 'Cerrar sesión'}
            </button>
          </div>
        </div>
      </header>
      {falloAlSalir && (
        <div className="mx-auto max-w-6xl px-4 pt-4 sm:px-6">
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
      )}
      <Contenido className="mx-auto max-w-6xl px-4 pt-8 pb-16 sm:px-6">
        <Outlet />
      </Contenido>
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
