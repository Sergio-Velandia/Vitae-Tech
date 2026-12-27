// Borrado de datos personales: todo solo para el admin. Lo que se busca va siempre en el cuerpo, nunca en la dirección, y no se
// guarda en el navegador.
import { pedir } from './cliente.ts'
import type { BorrarCuenta, BuscarDatos, CambiarMotivo, ConfirmarBorrado, NuevaSupresion, RegistroElegido, TacharDatos } from './contrato.gen.ts'
import type { Coincidencia, ResultadoBusqueda, SolicitudConConstancia } from './tipos.ts'

const BASE = '/api/supresiones'
export const rutaSolicitudes = `${BASE}?tamano=100`
export const rutaSolicitud = (id: string) => `${BASE}/${encodeURIComponent(id)}`
export const rutaArchivos = (id: string, codigo: string) => `${rutaSolicitud(id)}/archivos?equipo=${encodeURIComponent(codigo)}`
export const rutaArchivo = (id: string, archivoId: string) => `${rutaSolicitud(id)}/archivos/${encodeURIComponent(archivoId)}/contenido`

export const registrarSolicitud = (datos: { solicitadaEn: string; motivo: string; usuarioId: string | null }) =>
  pedir<SolicitudConConstancia>(BASE, { metodo: 'POST', cuerpo: datos satisfies NuevaSupresion })

export const cambiarMotivo = (id: string, motivo: string) =>
  pedir<unknown>(`${rutaSolicitud(id)}/motivo`, { metodo: 'PUT', cuerpo: { motivo } satisfies CambiarMotivo })

export const buscarDato = (id: string, fragmento: string) =>
  pedir<ResultadoBusqueda>(`${rutaSolicitud(id)}/buscar`, { metodo: 'POST', cuerpo: { fragmento } satisfies BuscarDatos })

/** O se tachan todos los elegidos, o ninguno. */
export const tacharDato = (id: string, fragmento: string, elegidas: readonly Coincidencia[]) => {
  const registros = elegidas.map(({ tabla, registroId, campo }) => ({ tabla, registroId, campo }) satisfies RegistroElegido)
  return pedir<unknown>(`${rutaSolicitud(id)}/tachar`, { metodo: 'POST', cuerpo: { fragmento, registros, confirmo: true } satisfies TacharDatos })
}

export const borrarArchivo = (id: string, archivoId: string) =>
  pedir<unknown>(`${rutaSolicitud(id)}/archivos/${encodeURIComponent(archivoId)}/borrar`, {
    metodo: 'POST',
    cuerpo: { confirmo: true } satisfies ConfirmarBorrado,
  })

export const borrarCuenta = (id: string, usuarioId: string) =>
  pedir<unknown>(`${rutaSolicitud(id)}/cuenta`, { metodo: 'POST', cuerpo: { usuarioId, confirmo: true } satisfies BorrarCuenta })

export const cerrarSolicitud = (id: string) => pedir<unknown>(`${rutaSolicitud(id)}/cierre`, { metodo: 'POST' })
