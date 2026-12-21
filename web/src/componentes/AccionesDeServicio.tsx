// Lo que se hace con un servicio desde la línea de vida: imprimir la orden (los dos roles) y, para el técnico,
// las tres copias y agregar evidencias. Registrar la etapa siguiente va arriba, en las acciones de la ficha.
import { Printer } from 'lucide-react'
import { useState } from 'react'
import { rutaFicha, descargarOrden } from '../api/equipos.ts'
import { ErrorSinConexion, SesionTerminada } from '../api/errores.ts'
import type { Equipo, Servicio } from '../api/tipos.ts'
import { numeroOrden } from '../utilidades/formato.ts'
import { abrirArchivo } from '../utilidades/guardarArchivo.ts'
import { Aviso } from './Aviso.tsx'
import { Boton, EnlaceBoton } from './Boton.tsx'

export function AccionesDeServicio({ equipo, servicio, esAdmin }: { equipo: Equipo; servicio: Servicio; esAdmin: boolean }) {
  const [abriendo, setAbriendo] = useState<'cliente' | 'todas' | null>(null)
  const [error, setError] = useState<string | null>(null)
  const numero = numeroOrden(servicio.numeroOrden)

  async function imprimir(copias: 'cliente' | 'todas') {
    if (abriendo) return
    setAbriendo(copias)
    setError(null)
    try {
      await abrirArchivo(() => descargarOrden(servicio, copias), `orden-${numero}.pdf`)
    } catch (fallo) {
      if (!(fallo instanceof SesionTerminada)) {
        setError(
          fallo instanceof ErrorSinConexion
            ? 'No se abrió la orden porque no hubo respuesta del servidor. Revisa tu conexión y vuelve a intentarlo.'
            : 'No se abrió la orden por una falla del sistema. Vuelve a intentarlo en un momento.',
        )
      }
    } finally {
      setAbriendo(null)
    }
  }

  return (
    <div className="mt-4">
      <div className="flex flex-wrap gap-3">
        <Boton variante="secundario" ocupado={abriendo === 'cliente'} textoOcupado="Preparando la orden…" onClick={() => void imprimir('cliente')}>
          <Printer aria-hidden className="size-5" />
          Imprimir orden
        </Boton>
        {esAdmin && (
          <Boton variante="secundario" ocupado={abriendo === 'todas'} textoOcupado="Preparando las copias…" onClick={() => void imprimir('todas')}>
            Imprimir las tres copias
          </Boton>
        )}
        {esAdmin && !servicio.entregado && equipo.estado === 'activo' && (
          <EnlaceBoton variante="secundario" a={`${rutaFicha(equipo)}/servicios/${servicio.id}/evidencia`}>
            Agregar evidencia
          </EnlaceBoton>
        )}
      </div>
      <Aviso>{error}</Aviso>
    </div>
  )
}
