import { Plus } from 'lucide-react'
import { Link } from 'react-router'
import { rutaSolicitudes } from '../../../api/supresiones.ts'
import type { ListaPaginada, SolicitudDeBorrado } from '../../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../../arranque/EnPagina.tsx'
import { EnlaceBoton } from '../../../componentes/Boton.tsx'
import { EstadoVacio } from '../../../componentes/EstadoVacio.tsx'
import { TARJETA } from '../../../componentes/tarjeta.ts'
import { dia } from '../../../utilidades/formato.ts'
import { useConsulta } from '../../../utilidades/useConsulta.ts'
import { EncabezadoAdministracion } from '../comun.tsx'
import { cuantos, estadoDe, LISTA, rutaDe } from './comun.ts'

export function PaginaBorrados() {
  const [consulta, reintentar] = useConsulta<ListaPaginada<SolicitudDeBorrado>>(rutaSolicitudes)
  return (
    <>
      <EncabezadoAdministracion
        titulo="Borrado de datos"
        accion={
          <EnlaceBoton a={`${LISTA}/nueva`}>
            <Plus aria-hidden className="size-5" />
            Registrar solicitud
          </EnlaceBoton>
        }
      >
        Las personas que pidieron que borres sus datos, tengan cuenta o no. Tienes 15 días hábiles para atender cada
        solicitud.
      </EncabezadoAdministracion>
      <div className="mt-6">
        {consulta.estado === 'cargando' && <CargaEnPagina texto="Cargando solicitudes" />}
        {consulta.estado === 'error' && <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />}
        {consulta.estado === 'lista' && <ListaSolicitudes lista={consulta.datos} />}
      </div>
    </>
  )
}

function ListaSolicitudes({ lista }: { lista: ListaPaginada<SolicitudDeBorrado> }) {
  if (lista.total === 0) {
    return (
      <EstadoVacio titulo="Todavía no hay solicitudes">
        <p>Cuando alguien te pida borrar sus datos, regístralo aquí para no pasarte del plazo.</p>
      </EstadoVacio>
    )
  }
  return (
    <>
      <p className="text-secundario">
        {cuantos(lista.total, 'solicitud', 'solicitudes')}
        {lista.total > lista.elementos.length && `; se muestran las primeras ${lista.elementos.length}`}.
      </p>
      <ul className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        {lista.elementos.map((solicitud) => (
          <li key={solicitud.id}>
            <Link to={rutaDe(solicitud)} className={`flex h-full flex-col gap-1 p-4 hover:border-texto ${TARJETA}`}>
              <span className="text-lg font-semibold">Solicitud del {dia(solicitud.solicitadaEn)}</span>
              <span className={`text-sm ${solicitud.atendidaEn ? 'text-secundario' : 'font-semibold'}`}>{estadoDe(solicitud)}.</span>
              <span className="text-sm break-words text-secundario">{solicitud.motivo}</span>
              <span className="text-sm text-secundario">
                {solicitud.borrados === 0 ? 'Todavía no se ha borrado nada.' : `${cuantos(solicitud.borrados, 'dato borrado', 'datos borrados')}.`}
              </span>
            </Link>
          </li>
        ))}
      </ul>
    </>
  )
}
