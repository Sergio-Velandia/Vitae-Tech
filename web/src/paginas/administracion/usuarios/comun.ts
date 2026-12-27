// Lo que comparten las páginas de usuarios.
import { rutaEmpresas } from '../../../api/administracion.ts'
import { ErrorApi, ErrorSinConexion, SesionTerminada } from '../../../api/errores.ts'
import type { Empresa, ListaPaginada, UsuarioAdministrado } from '../../../api/tipos.ts'
import { useConsulta } from '../../../utilidades/useConsulta.ts'

export const LISTA = '/administracion/usuarios'
export const rutaDe = (usuario: Pick<UsuarioAdministrado, 'id'>) => `${LISTA}/${usuario.id}`

/** El estado de una cuenta, en palabras. */
export function estadoDeCuenta(usuario: UsuarioAdministrado): string {
  if (usuario.datosBorradosEn) return 'Datos borrados: no puede volver a entrar'
  if (!usuario.activo) return 'Inactiva: no puede iniciar sesión'
  if (!usuario.tieneContrasena) return 'Sin contraseña: falta el enlace de invitación'
  return 'Activa'
}

export const rolDe = (usuario: UsuarioAdministrado) => (usuario.rol === 'admin' ? 'Técnico' : 'Cliente')

/** Un mensaje para una acción que falló, sin repetir lo que ya maneja la sesión. */
export function mensajeDeFallo(fallo: unknown, que: string): string | null {
  if (fallo instanceof SesionTerminada) return null
  if (fallo instanceof ErrorApi) return fallo.detalle ?? fallo.titulo
  if (fallo instanceof ErrorSinConexion) return `No se ${que}: no hubo respuesta del servidor. Revisa tu conexión y vuelve a intentarlo.`
  return `No se ${que} por una falla del sistema. Vuelve a intentarlo en un momento.`
}

/** Usuarios y empresas a la vez: la lista y el detalle nombran las empresas de cada cliente. */
export function useUsuariosYEmpresas<T>(rutaPrincipal: string) {
  const [principal, reintentarPrincipal] = useConsulta<T>(rutaPrincipal)
  const [empresas, reintentarEmpresas] = useConsulta<ListaPaginada<Empresa>>(rutaEmpresas())
  const reintentar = () => {
    reintentarPrincipal()
    reintentarEmpresas()
  }
  if (principal.estado === 'error') return { estado: 'error' as const, error: principal.error, reintentar }
  if (empresas.estado === 'error') return { estado: 'error' as const, error: empresas.error, reintentar }
  if (principal.estado === 'cargando' || empresas.estado === 'cargando') return { estado: 'cargando' as const }
  return { estado: 'lista' as const, datos: principal.datos, empresas: empresas.datos.elementos }
}

const CORREO = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

export function validarDatos(v: { nombre: string; correo: string }) {
  const nombre = v.nombre.trim()
  const correo = v.correo.trim()
  return {
    nombre: !nombre ? 'Escribe el nombre completo.' : nombre.length < 2 || nombre.length > 200 ? 'Debe tener entre 2 y 200 caracteres.' : undefined,
    correo: !correo
      ? 'Escribe el correo con el que va a iniciar sesión.'
      : !CORREO.test(correo) || correo.length > 254
        ? 'Escribe un correo completo, como nombre@empresa.com.'
        : undefined,
  }
}
