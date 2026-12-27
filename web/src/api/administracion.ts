// Empresas, usuarios, membresías e invitaciones: todo solo para el admin. La app solo crea clientes; un segundo
// técnico se crea por Swagger. Las contraseñas siempre las define cada persona con su enlace de invitación.
import { pedir } from './cliente.ts'
import type { ActualizarEmpresa, ActualizarUsuario } from './contrato.gen.ts'
import type { Empresa, Invitacion, TipoEmpresa, UsuarioAdministrado } from './tipos.ts'

export const TAMANO_ADMINISTRACION = 100

export const rutaEmpresas = (pagina = 1) => `/api/empresas?pagina=${pagina}&tamano=${TAMANO_ADMINISTRACION}`
export const rutaEmpresa = (id: string) => `/api/empresas/${encodeURIComponent(id)}`
export const rutaUsuarios = (pagina = 1) => `/api/usuarios?pagina=${pagina}&tamano=${TAMANO_ADMINISTRACION}`
export const rutaUsuario = (id: string) => `/api/usuarios/${encodeURIComponent(id)}`

export interface DatosEmpresa {
  nombre: string
  tipo: TipoEmpresa
  contacto: string
}

export const crearEmpresa = (datos: DatosEmpresa) => pedir<Empresa>('/api/empresas', { metodo: 'POST', cuerpo: datos })

/** `version`: la de los datos que se estaban viendo. Si alguien los cambió, la API responde 409. */
export const actualizarEmpresa = (id: string, datos: DatosEmpresa & { activa: boolean; version: number }) =>
  pedir<Empresa>(rutaEmpresa(id), { metodo: 'PUT', cuerpo: datos satisfies ActualizarEmpresa })

export const desactivarEmpresa = (id: string) => pedir<unknown>(rutaEmpresa(id), { metodo: 'DELETE' })

/** Crea un cliente sin contraseña: la define con su enlace de invitación. El técnico declaró que la persona lo autorizó. */
export const crearCliente = (nombre: string, correo: string) =>
  pedir<UsuarioAdministrado>('/api/usuarios', { metodo: 'POST', cuerpo: { nombre, correo, rol: 'cliente', personaAutorizo: true } })

export const actualizarUsuario = (id: string, datos: { nombre: string; correo: string; activo: boolean; version: number }) =>
  pedir<UsuarioAdministrado>(rutaUsuario(id), { metodo: 'PUT', cuerpo: { ...datos, nuevaContrasena: null } satisfies ActualizarUsuario })

export const desactivarUsuario = (id: string) => pedir<unknown>(rutaUsuario(id), { metodo: 'DELETE' })

export const asignarEmpresa = (usuarioId: string, empresaId: string) =>
  pedir<unknown>(`${rutaUsuario(usuarioId)}/membresias/${encodeURIComponent(empresaId)}`, { metodo: 'PUT' })

export const quitarEmpresa = (usuarioId: string, empresaId: string) =>
  pedir<unknown>(`${rutaUsuario(usuarioId)}/membresias/${encodeURIComponent(empresaId)}`, { metodo: 'DELETE' })

export const generarInvitacion = (usuarioId: string) =>
  pedir<Invitacion>(`${rutaUsuario(usuarioId)}/invitacion`, { metodo: 'POST' })
