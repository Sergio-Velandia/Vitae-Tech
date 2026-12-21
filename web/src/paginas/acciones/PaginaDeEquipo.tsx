import { ChevronLeft } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link, useParams } from 'react-router'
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

interface Props {
  titulo: string
  soloAdmin?: boolean
  /** Si la acción no aplica al equipo en su estado actual, por qué (se muestra en lugar del formulario). */
  noDisponible?: (equipo: Equipo) => string | null
  children: (equipo: Equipo) => ReactNode
}

/** Una página que actúa sobre un equipo (/equipos/:codigo/...): lo carga y pone el título y el regreso a la ficha. */
export function PaginaDeEquipo({ titulo, soloAdmin = false, noDisponible, children }: Props) {
  const usuario = useUsuario()
  const { codigo: delEnlace = '' } = useParams()
  const codigo = delEnlace.trim().toUpperCase()
  const [consulta, reintentar] = useConsulta<Equipo>(rutaEquipo(codigo))

  if (soloAdmin && usuario.rol !== 'admin') return <PaginaSoloDelTecnico />
  if (consulta.estado === 'cargando') return <CargaEnPagina texto={`Cargando el equipo ${codigo}`} />
  if (consulta.estado === 'error') {
    return consulta.error instanceof ErrorApi && consulta.error.status === 404 ? (
      <EquipoNoEncontrado codigo={codigo} />
    ) : (
      <ErrorEnPagina error={consulta.error} alReintentar={reintentar} nivel={1} />
    )
  }
  const equipo = consulta.datos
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
        children(equipo)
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
