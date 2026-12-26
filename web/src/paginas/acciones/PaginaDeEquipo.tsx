import { ChevronLeft } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import { pedir } from '../../api/cliente.ts'
import { ErrorApi } from '../../api/errores.ts'
import { rutaEquipo, rutaFicha } from '../../api/equipos.ts'
import type { Equipo } from '../../api/tipos.ts'
import { CargaEnPagina, EquipoNoEncontrado, ErrorEnPagina, PaginaSoloDelTecnico } from '../../arranque/EnPagina.tsx'
import { Aviso } from '../../componentes/Aviso.tsx'
import { EnlaceBoton } from '../../componentes/Boton.tsx'
import { TituloPagina } from '../../componentes/Marcos.tsx'
import { useUsuario } from '../../sesion/contexto.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { useTitulo } from '../../utilidades/useTitulo.ts'
import type { Impedimento } from '../../utilidades/vigencia.ts'

/**
 * Vuelve a pedir el equipo sin cerrar el formulario, o dice por qué la acción ya no aplica. `impide` agrega una razón propia del
 * formulario: si la hay, la página se queda como estaba, con lo escrito a la vista.
 */
export type RecargarEquipo = (impide?: (equipo: Equipo) => string | null) => Promise<Equipo | Impedimento>

interface Props {
  titulo: string
  soloAdmin?: boolean
  /** Si la acción no aplica al equipo en su estado actual, por qué (se muestra en lugar del formulario). */
  noDisponible?: (equipo: Equipo) => string | null
  children: (equipo: Equipo, recargar: RecargarEquipo) => ReactNode
}

/** Una página que actúa sobre un equipo (/equipos/:codigo/...): lo carga y pone el título y el regreso a la ficha. */
export function PaginaDeEquipo({ titulo, soloAdmin = false, noDisponible, children }: Props) {
  const usuario = useUsuario()
  const { codigo: delEnlace = '' } = useParams()
  const codigo = delEnlace.trim().toUpperCase()
  const [consulta, reintentar] = useConsulta<Equipo>(rutaEquipo(codigo))
  const [masNuevo, setMasNuevo] = useState<Equipo | null>(null)

  if (soloAdmin && usuario.rol !== 'admin') return <PaginaSoloDelTecnico />
  if (consulta.estado === 'cargando') return <CargaEnPagina texto={`Cargando el equipo ${codigo}`} />
  if (consulta.estado === 'error') {
    return consulta.error instanceof ErrorApi && consulta.error.status === 404 ? (
      <EquipoNoEncontrado codigo={codigo} />
    ) : (
      <ErrorEnPagina error={consulta.error} alReintentar={reintentar} nivel={1} />
    )
  }
  const equipo = masNuevo?.id === consulta.datos.id ? masNuevo : consulta.datos

  const recargar: RecargarEquipo = async (impide) => {
    try {
      const nuevo = await pedir<Equipo>(rutaEquipo(codigo))
      const razon = noDisponible?.(nuevo) ?? impide?.(nuevo)
      if (razon) return { impedimento: razon }
      setMasNuevo(nuevo)
      return nuevo
    } catch (error) {
      if (error instanceof ErrorApi && error.status === 404) return { impedimento: 'Tu cuenta ya no tiene acceso a este equipo.' }
      throw error
    }
  }

  const motivo = noDisponible?.(equipo) ?? null
  return (
    <Encabezado titulo={titulo} equipo={equipo}>
      {motivo ? (
        <div className="mt-6 max-w-2xl space-y-4">
          <Aviso tipo="informacion">{motivo}</Aviso>
          <EnlaceBoton a={rutaFicha(equipo)} variante="secundario">
            Volver a la ficha
          </EnlaceBoton>
        </div>
      ) : (
        children(equipo, recargar)
      )}
    </Encabezado>
  )
}

function Encabezado({ titulo, equipo, children }: { titulo: string; equipo: Equipo; children: ReactNode }) {
  useTitulo(`${titulo}, ${equipo.codigoQr}`)
  return (
    <>
      <Link
        to={rutaFicha(equipo)}
        className="-ml-1 inline-flex min-h-11 items-center gap-1 pr-2 text-secundario hover:text-texto"
      >
        <ChevronLeft aria-hidden className="size-5" />
        Ficha de <span className="font-mono" translate="no">{equipo.codigoQr}</span>
      </Link>
      <TituloPagina>{titulo}</TituloPagina>
      <p className="mt-1 text-secundario">
        {equipo.marca} {equipo.modelo}, de {equipo.empresaNombre}.
      </p>
      {children}
    </>
  )
}
