// La API de un equipo para las pruebas de las acciones del técnico y del cliente.
import type { Equipo, EventoHistorial, Usuario } from '../api/tipos.ts'
import { conSesion, json, type PeticionSimulada } from './apiSimulada.ts'
import { equipoDePrueba, historialDePrueba, ID_EQUIPO, pagina } from './equiposDePrueba.ts'

export const RUTA_EQUIPO = `GET /api/equipos/codigo/${equipoDePrueba.codigoQr}`
export const FICHA = `/equipos/${equipoDePrueba.codigoQr}`

/** El historial con el servicio en curso (e5) en la etapa dada. */
export function historialEnEtapa(etapa: 'ingreso' | 'diagnostico' | 'tratamiento'): EventoHistorial[] {
  return historialDePrueba.map((evento) =>
    evento.id === 'e5' && evento.servicio
      ? {
          ...evento,
          servicio: {
            ...evento.servicio,
            etapaActual: etapa,
            etapas: evento.servicio.etapas.slice(0, etapa === 'ingreso' ? 1 : 2),
          },
        }
      : evento,
  )
}

/** Sin servicio en curso: el último servicio está entregado. */
export const historialSinServicioAbierto = historialDePrueba.filter((evento) => evento.id !== 'e5')

interface Opciones {
  usuario: Usuario
  equipo?: Equipo
  historial?: EventoHistorial[]
  extra?: Record<string, (peticion: PeticionSimulada) => Response | Promise<Response>>
}

export function apiDelEquipo({ usuario, equipo = equipoDePrueba, historial = historialDePrueba, extra = {} }: Opciones) {
  return conSesion({
    'GET /api/auth/me': () => json(usuario),
    [RUTA_EQUIPO]: () => json(equipo),
    [`GET /api/equipos/${ID_EQUIPO}/etiqueta`]: () => new Response('<svg/>', { headers: { 'Content-Type': 'image/svg+xml' } }),
    [`GET /api/equipos/${ID_EQUIPO}/foto`]: () => new Response('jpeg', { headers: { 'Content-Type': 'image/jpeg' } }),
    [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json(pagina(historial)),
    [`GET /api/equipos/${ID_EQUIPO}/interno`]: () => json(pagina([])),
    [`GET /api/equipos/${ID_EQUIPO}/traslados`]: () => json([]),
    ...Object.fromEntries(
      historial.flatMap(({ servicio }) => (servicio ? [[`GET /api/servicios/${servicio.id}`, () => json(servicio)]] : [])),
    ),
    ...extra,
  })
}

/** Error de validación de la API, como lo arma ASP.NET Core (claves en PascalCase). */
export function errorDeValidacion(errores: Record<string, string[]>): Response {
  return json({ title: 'Los datos no son válidos.', status: 400, errors: errores }, 400)
}
