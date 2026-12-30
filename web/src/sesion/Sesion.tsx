import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { cerrarSesion, escucharAutorizacionPendiente, escucharFinDeSesion, iniciarSesion, obtenerUsuario, renovarSesion } from '../api/cliente.ts'
import { ErrorApi, ErrorSinConexion, SesionTerminada } from '../api/errores.ts'
import { borrarBorradores } from '../utilidades/borrador.ts'
import { Contexto, type EstadoSesion } from './contexto.ts'

function estadoPorError(error: unknown): EstadoSesion {
  if (error instanceof SesionTerminada) return { tipo: 'anonima', terminada: true }
  if (error instanceof ErrorSinConexion) return { tipo: 'sin-conexion' }
  if (error instanceof ErrorApi && error.status === 429) return { tipo: 'espera', segundos: error.reintentarEnSegundos }
  return { tipo: 'error-sistema' }
}

/** Al cargar la página, recupera la sesión con la cookie (el token de acceso no sobrevive a una recarga). */
async function comprobarSesion(): Promise<EstadoSesion> {
  try {
    if (!(await renovarSesion())) return { tipo: 'anonima', terminada: false }
    return { tipo: 'activa', usuario: await obtenerUsuario() }
  } catch (error) {
    return estadoPorError(error)
  }
}

export function ProveedorSesion({ children }: { children: ReactNode }) {
  const [estado, setEstado] = useState<EstadoSesion>({ tipo: 'comprobando' })

  useEffect(() => {
    let vigente = true
    // En modo estricto este efecto corre dos veces; renovarSesion comparte la petición en curso, así que la API
    // recibe una sola renovación.
    void comprobarSesion().then((nuevo) => {
      if (vigente) setEstado(nuevo)
    })
    return () => {
      vigente = false
    }
  }, [])

  useEffect(() => escucharFinDeSesion(() => setEstado({ tipo: 'anonima', terminada: true })), [])

  useEffect(
    () =>
      escucharAutorizacionPendiente(() =>
        setEstado((e) => (e.tipo === 'activa' ? { ...e, usuario: { ...e.usuario, autorizacionPendiente: true } } : e)),
      ),
    [],
  )

  const entrar = useCallback(async (correo: string, contrasena: string) => {
    await iniciarSesion(correo, contrasena)
    setEstado({ tipo: 'activa', usuario: await obtenerUsuario() })
  }, [])

  const recargarUsuario = useCallback(async () => {
    setEstado({ tipo: 'activa', usuario: await obtenerUsuario() })
  }, [])

  const salir = useCallback(async () => {
    await cerrarSesion()
    borrarBorradores()
    setEstado({ tipo: 'anonima', terminada: false, salio: true })
  }, [])

  const reintentar = useCallback(() => {
    setEstado({ tipo: 'comprobando' })
    void comprobarSesion().then(setEstado)
  }, [])

  const valor = useMemo(() => ({ estado, entrar, salir, recargarUsuario, reintentar }), [estado, entrar, salir, recargarUsuario, reintentar])
  return <Contexto.Provider value={valor}>{children}</Contexto.Provider>
}
