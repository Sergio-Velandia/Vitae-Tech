// Contratos de la API que usa el frontend. Los nombres siguen el JSON de la API (camelCase; enums en snake_case).

export type Rol = 'admin' | 'cliente'

export type TipoEmpresa = 'empresa' | 'persona_natural'

export interface EmpresaDelUsuario {
  id: string
  nombre: string
  tipo: TipoEmpresa
}

/** GET /api/auth/me */
export interface Usuario {
  id: string
  nombre: string
  correo: string
  rol: Rol
  empresas: EmpresaDelUsuario[]
}

/** Cuerpo de login y de refresh. El refresh token no viene aquí: queda en la cookie HttpOnly vitae_sesion. */
export interface RespuestaTokens {
  tokenAcceso: string
  expiraEn: string
  refreshExpiraEn: string
  tipoToken: 'Bearer'
}

/** Cuerpo de error de la API (RFC 9457). Los errores de validación traen `errors` por campo. */
export interface DetalleProblema {
  title?: string
  detail?: string
  status?: number
  errors?: Record<string, string[]>
}
