// Qué cambió una corrección y cómo se nombra.
import type { Correccion, EventoHistorial } from '../../api/tipos.ts'
import { NOMBRE_ETAPA, numeroOrden } from '../../utilidades/formato.ts'

export const esObjeto = (valor: unknown): valor is Record<string, unknown> =>
  typeof valor === 'object' && valor !== null && !Array.isArray(valor)

/** Los campos que cambió una corrección. Las del equipo traen dos secciones; las de un evento, los campos directos. */
export function camposCorregidos(correccion: Correccion): { clave: string; antes: unknown; ahora: unknown }[] {
  function campos(antes: unknown, ahora: unknown) {
    if (!esObjeto(ahora)) return []
    const previo = esObjeto(antes) ? antes : {}
    return Object.entries(ahora)
      .filter(([clave]) => clave !== 'etapa')
      .map(([clave, valor]) => ({ clave, antes: previo[clave], ahora: valor }))
      .filter(({ antes: a, ahora: b }) => JSON.stringify(a) !== JSON.stringify(b))
  }
  if (correccion.objetivo === 'equipo') {
    const anterior = esObjeto(correccion.versionAnterior) ? correccion.versionAnterior : {}
    return esObjeto(correccion.versionNueva)
      ? Object.entries(correccion.versionNueva).flatMap(([seccion, nueva]) => campos(anterior[seccion], nueva))
      : []
  }
  return campos(correccion.versionAnterior, correccion.versionNueva)
}

/** Poner o cambiar la foto se guarda como una corrección de la ficha, pero no corrige ningún error: lleva su título. */
export function tituloDeFoto(correccion: Correccion): string | null {
  const cambios = camposCorregidos(correccion)
  if (correccion.datosPersonales.length > 0 || cambios.length !== 1 || cambios[0]?.clave !== 'fotoAdjuntoId') return null
  return cambios[0].antes == null ? 'Foto agregada' : 'Foto cambiada'
}

/** Qué corrige: "Diagnóstico del servicio N.º 000001" o, en el resumen de una línea, "Diagnóstico del N.º 000001". */
export function queCorrige(correccion: Correccion, porId: Map<string, EventoHistorial>, corto = false): string {
  const del = corto ? 'del N.º' : 'del servicio N.º'
  if (correccion.objetivo === 'equipo') return 'Datos del equipo'
  const nueva = correccion.versionNueva
  const etapa = esObjeto(nueva) && typeof nueva.etapa === 'string' && nueva.etapa in NOMBRE_ETAPA
    ? NOMBRE_ETAPA[nueva.etapa as keyof typeof NOMBRE_ETAPA]
    : null
  const corregido = correccion.eventoCorregidoId ? porId.get(correccion.eventoCorregidoId) : undefined
  if (corregido?.servicio) return `${etapa ?? 'Datos'} ${del} ${numeroOrden(corregido.servicio.numeroOrden)}`
  if (corregido?.cambio) {
    const { componente, numeroOrden: numero } = corregido.cambio
    return `Cambio de ${componente}${numero === null ? '' : ` ${del} ${numeroOrden(numero)}`}`
  }
  return 'Un evento anterior'
}
