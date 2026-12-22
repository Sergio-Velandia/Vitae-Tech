// Un equipo en una lista: su código, qué es, en qué estado está y su último servicio.
import { Archive, Ban, CircleCheck, Clock, type LucideIcon } from 'lucide-react'
import { Link } from 'react-router'
import { rutaFicha } from '../api/equipos.ts'
import type { Equipo, EstadoEquipo } from '../api/tipos.ts'
import { NOMBRE_ESTADO, NOMBRE_TIPO_EQUIPO, textoUltimoServicio } from '../utilidades/formato.ts'

/** El borde distingue los estados además del icono y el texto: el color nunca es la única señal. */
const ESTADOS: Record<EstadoEquipo, { icono: LucideIcon; clases: string }> = {
  activo: { icono: CircleCheck, clases: 'border-borde text-texto' },
  pendiente: { icono: Clock, clases: 'border-acento text-acento' },
  de_baja: { icono: Archive, clases: 'border-dashed border-borde text-secundario' },
  rechazado: { icono: Ban, clases: 'border-dashed border-borde text-secundario' },
}

export function EtiquetaEstado({ estado }: { estado: EstadoEquipo }) {
  const { icono: Icono, clases } = ESTADOS[estado]
  return (
    <span className={`inline-flex items-center gap-1.5 rounded-md border px-2 py-0.5 text-sm ${clases}`}>
      <Icono aria-hidden className="size-4 shrink-0" />
      {NOMBRE_ESTADO[estado]}
    </span>
  )
}

export function TarjetaEquipo({ equipo, conEmpresa }: { equipo: Equipo; conEmpresa: boolean }) {
  return (
    <Link
      to={rutaFicha(equipo)}
      className="flex h-full flex-col gap-1 rounded-md border border-borde/50 bg-panel p-4 hover:border-texto"
    >
      <span className="flex flex-wrap items-center justify-between gap-2">
        {/* La placa de la etiqueta pegada en el equipo. Solo en las listas: en la ficha ya está la etiqueta completa. */}
        <span className="placa font-mono text-sm" translate="no">
          {equipo.codigoQr}
        </span>
        <EtiquetaEstado estado={equipo.estado} />
      </span>
      <span className="text-lg font-semibold break-words">
        {equipo.marca} {equipo.modelo}
      </span>
      <span className="text-sm text-secundario">
        {NOMBRE_TIPO_EQUIPO[equipo.tipo]}
        {conEmpresa && ` de ${equipo.empresaNombre}`}
      </span>
      <span className="mt-1 text-sm">{textoUltimoServicio(equipo)}</span>
    </Link>
  )
}
