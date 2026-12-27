import type { DetalleProblema } from './tipos.ts'

/**
 * La API respondió con un error que la persona puede resolver (4xx): credenciales, validación, límite de intentos.
 * Se muestra junto al formulario, en los colores de la base.
 */
export class ErrorApi extends Error {
  readonly status: number
  readonly titulo: string
  readonly detalle: string | undefined
  readonly errores: Readonly<Record<string, readonly string[]>>
  /** El caso, si la API lo nombra: "version_desactualizada", "autorizacion_pendiente", "aviso_cambio". */
  readonly codigo: string | undefined
  /** Segundos de la cabecera Retry-After (429). */
  readonly reintentarEnSegundos: number | undefined

  constructor(status: number, problema: DetalleProblema, reintentarEnSegundos?: number) {
    super(problema.detail ?? problema.title ?? `La API respondió ${status}.`)
    this.name = 'ErrorApi'
    this.status = status
    this.titulo = problema.title ?? ''
    this.detalle = problema.detail ?? undefined
    this.errores = problema.errors ?? {}
    this.codigo = problema.codigo
    this.reintentarEnSegundos = reintentarEnSegundos
  }

  /** Mensajes de un campo. La API puede nombrarlo "Contrasena" o "contrasena": no importan las mayúsculas. */
  erroresDe(campo: string): readonly string[] {
    const buscado = campo.toLowerCase()
    return Object.entries(this.errores)
      .filter(([nombre]) => nombre.toLowerCase() === buscado)
      .flatMap(([, mensajes]) => mensajes)
  }
}

/**
 * No hubo respuesta de la API: no hay internet, o la API está caída y el proxy respondió 502, 503 o 504. Lo dice el
 * recuadro de arranque.
 */
export class ErrorSinConexion extends Error {
  constructor() {
    super('No hubo respuesta del servidor.')
    this.name = 'ErrorSinConexion'
  }
}

/** El servidor falló (5xx) o respondió algo inesperado. Lo dice el recuadro de arranque. */
export class ErrorDelSistema extends Error {
  readonly status: number | undefined

  constructor(status?: number) {
    super(status ? `El servidor respondió ${status}.` : 'El servidor respondió algo inesperado.')
    this.name = 'ErrorDelSistema'
    this.status = status
  }
}

/** La sesión venció o se cerró en otro lado: hay que iniciar sesión de nuevo. */
export class SesionTerminada extends Error {
  constructor() {
    super('La sesión terminó.')
    this.name = 'SesionTerminada'
  }
}
