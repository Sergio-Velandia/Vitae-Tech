// Piezas de las páginas de administración: solo existen para el técnico.
import { ChevronLeft } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link, NavLink, Outlet, useLocation } from 'react-router'
import { PaginaSoloDelTecnico } from '../../arranque/EnPagina.tsx'
import { Aviso } from '../../componentes/Aviso.tsx'
import { TituloPagina } from '../../componentes/Marcos.tsx'
import { TARJETA } from '../../componentes/tarjeta.ts'
import { AvisoSoloLectura } from '../../demo/SoloFueraDeLaDemo.tsx'
import { useUsuario } from '../../sesion/contexto.ts'
import { useTitulo } from '../../utilidades/useTitulo.ts'

/** Las rutas /administracion/*: para el cliente no existen, y no se pide nada a la API. */
export function SoloAdministrador() {
  return useUsuario().rol === 'admin' ? <Outlet /> : <PaginaSoloDelTecnico />
}

function Pestana({ a, children }: { a: string; children: string }) {
  return (
    <NavLink
      to={a}
      className="inline-flex min-h-11 items-center border-b-2 border-transparent hover:border-borde aria-[current=page]:border-acento aria-[current=page]:font-semibold"
    >
      {children}
    </NavLink>
  )
}

/** Encabezado de una lista de administración: título, explicación y las pestañas. */
export function EncabezadoAdministracion({ titulo, accion, children }: { titulo: string; accion?: ReactNode; children: ReactNode }) {
  useTitulo(titulo)
  return (
    <>
      <nav aria-label="Administración" className="flex gap-6 border-b border-borde/40">
        <Pestana a="/administracion/empresas">Empresas</Pestana>
        <Pestana a="/administracion/usuarios">Usuarios</Pestana>
        <Pestana a="/administracion/borrados">Borrado de datos</Pestana>
      </nav>
      <div className="mt-6 flex flex-wrap items-end justify-between gap-4">
        <TituloPagina>{titulo}</TituloPagina>
        {accion}
      </div>
      <p className="mt-2 max-w-prose text-secundario">{children}</p>
      <AvisoSoloLectura />
      <AvisoDeNavegacion />
    </>
  )
}

/** Encabezado de una página dentro de la administración: enlace de vuelta y título. */
export function EncabezadoDetalle({ volver, textoVolver, titulo, children }: { volver: string; textoVolver: string; titulo: string; children?: ReactNode }) {
  useTitulo(titulo)
  return (
    <>
      <Link to={volver} className="-ml-1 inline-flex min-h-11 items-center gap-1 pr-2 text-secundario hover:text-texto">
        <ChevronLeft aria-hidden className="size-5" />
        {textoVolver}
      </Link>
      <TituloPagina>{titulo}</TituloPagina>
      {children && <p className="mt-1 max-w-prose text-secundario">{children}</p>}
      <AvisoSoloLectura />
      <AvisoDeNavegacion />
    </>
  )
}

/** Lo que se acaba de hacer en otra página ("Creaste la empresa…"). */
export function AvisoDeNavegacion() {
  const aviso = (useLocation().state as { aviso?: string } | null)?.aviso
  if (!aviso) return null
  return (
    <div className="mt-6">
      <Aviso tipo="informacion">{aviso}</Aviso>
    </div>
  )
}

/** Una sección de una página de detalle, con su título. */
export function Seccion({ titulo, children }: { titulo: string; children: ReactNode }) {
  return (
    <section aria-label={titulo} className={`mt-6 p-4 sm:p-6 ${TARJETA}`}>
      <h2 className="text-xl font-semibold">{titulo}</h2>
      <div className="mt-3">{children}</div>
    </section>
  )
}
