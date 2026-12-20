import { TituloPagina } from '../componentes/Marcos.tsx'
import { useUsuario } from '../sesion/contexto.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'

/** Inicio de la sesión. La lista de equipos llega en el bloque 4 de la Fase 4. */
export function PaginaEquipos() {
  useTitulo('Equipos')
  const usuario = useUsuario()
  return (
    <>
      <TituloPagina>Equipos</TituloPagina>
      <p className="mt-3 text-secundario">
        Sesión iniciada como <span className="text-texto">{usuario.nombre}</span> ({usuario.correo}).
      </p>
    </>
  )
}
