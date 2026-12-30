// El aviso de privacidad y la política son públicos: se leen sin sesión. Autorizarlos sí la pide.
import { pedir } from './cliente.ts'
import type { AutorizarTratamiento } from './contrato.gen.ts'

/** Sin versión, la vigente. Una anterior sirve para saber qué leyó quien la autorizó. */
export const rutaPrivacidad = (version?: number) => `/api/privacidad${version ? `?version=${version}` : ''}`

/** `versionAviso`: la que se leyó. Si hay otra más nueva que obliga a autorizar, la API responde 409. */
export const autorizarTratamiento = (versionAviso: number) =>
  pedir<unknown>('/api/privacidad/autorizacion', { metodo: 'POST', cuerpo: { versionAviso, acepto: true } satisfies AutorizarTratamiento })
