// El detalle de un servicio: sus etapas, sus evidencias y lo que se puede hacer con él.
import { useState } from 'react'
import { pedirArchivo } from '../../api/cliente.ts'
import { rutaEvidencia } from '../../api/equipos.ts'
import { SesionTerminada } from '../../api/errores.ts'
import type { EventoHistorial, Evidencia, Servicio } from '../../api/tipos.ts'
import { fechaHora, NOMBRE_ETAPA, NOMBRE_EVIDENCIA, numeroOrden, tamanoArchivo } from '../../utilidades/formato.ts'
import { guardarArchivo } from '../../utilidades/guardarArchivo.ts'
import { useArchivo } from '../../utilidades/useArchivo.ts'
import { AccionesDeServicio } from '../AccionesDeServicio.tsx'
import { Aviso } from '../Aviso.tsx'
import { Boton } from '../Boton.tsx'
import { ImagenProtegida } from '../ImagenProtegida.tsx'
import { ParteInternaDelEvento } from '../ParteInternaDelEvento.tsx'
import { useCorregible, useLinea } from './contexto.ts'
import { EnlaceCorregir, Texto } from './Texto.tsx'

export function DetalleServicio({ evento, servicio }: { evento: EventoHistorial; servicio: Servicio }) {
  const { equipo, esAdmin, partes } = useLinea()
  const numero = numeroOrden(servicio.numeroOrden)
  return (
    <>
      <Texto nombre="Lo que busca el cliente">{servicio.loQueBuscaCliente}</Texto>
      {/* Solo las etapas registradas: las que faltan se ven en el recorrido, arriba en la ficha. */}
      <ol aria-label={`Etapas del servicio N.º ${numero}`} className="mt-5 max-w-prose space-y-5">
        {servicio.etapas.map((etapa) => (
          <EtapaDelServicio key={etapa.etapa} servicio={servicio} etapa={etapa} />
        ))}
      </ol>
      <Evidencias servicio={servicio} />
      <AccionesDeServicio servicio={servicio} esAdmin={esAdmin} />
      {esAdmin && partes && (
        <ParteInternaDelEvento equipo={equipo} eventoId={evento.id} evento={`Servicio N.º ${numero}`} parte={partes.get(evento.id)} />
      )}
    </>
  )
}

/** Una etapa con su fecha y todo lo que se escribió en ella. */
function EtapaDelServicio({ servicio, etapa }: { servicio: Servicio; etapa: Servicio['etapas'][number] }) {
  const ficha = useCorregible()
  return (
    <li>
      <h4 className="font-semibold">{NOMBRE_ETAPA[etapa.etapa]}</h4>
      <p className="text-sm text-secundario">
        <time dateTime={etapa.fecha}>{fechaHora(etapa.fecha)}</time>
        {etapa.corregida && '. Se corrigió después: la corrección, con su motivo, está en la línea de vida.'}
      </p>
      {/* Sin nombre: el título de la etapa ya dice "Diagnóstico". */}
      <Texto>{etapa.diagnostico}</Texto>
      <Texto nombre="Solución propuesta">{etapa.solucionPropuesta}</Texto>
      <Texto nombre="Lo que se hizo">{etapa.loQueSeHizo}</Texto>
      <Texto nombre="Por qué se hizo">{etapa.motivo}</Texto>
      <Texto nombre="Observación">{etapa.observacion}</Texto>
      {ficha && (
        <EnlaceCorregir a={`${ficha}/servicios/${servicio.id}/etapas/${etapa.etapa}/corregir`}>{`Corregir ${NOMBRE_ETAPA[etapa.etapa]}`}</EnlaceCorregir>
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
      {evidencia.borrada && <p className="mt-2">Este archivo se borró porque tenía datos personales. En su lugar hay una imagen que lo dice.</p>}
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
        alt={evidencia.borrada ? 'Archivo borrado: tenía datos personales.' : descripcion}
        cargando="Cargando la imagen…"
        fallo="No se pudo cargar la imagen. Vuelve a intentarlo."
        className="max-h-80 w-auto max-w-full rounded-md"
      />
    </div>
  )
}
