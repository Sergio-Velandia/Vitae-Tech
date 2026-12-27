import { Plus } from 'lucide-react'
import { Link } from 'react-router'
import { rutaUsuarios } from '../../../api/administracion.ts'
import type { Empresa, ListaPaginada, UsuarioAdministrado } from '../../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../../arranque/EnPagina.tsx'
import { EnlaceBoton } from '../../../componentes/Boton.tsx'
import { EstadoVacio } from '../../../componentes/EstadoVacio.tsx'
import { TARJETA } from '../../../componentes/tarjeta.ts'
import { EncabezadoAdministracion } from '../comun.tsx'
import { estadoDeCuenta, LISTA, rolDe, rutaDe, useUsuariosYEmpresas } from './comun.ts'

export function PaginaUsuarios() {
  const consulta = useUsuariosYEmpresas<ListaPaginada<UsuarioAdministrado>>(rutaUsuarios())
  return (
    <>
      <EncabezadoAdministracion
        titulo="Usuarios"
        accion={
          <EnlaceBoton a={`${LISTA}/nuevo`}>
            <Plus aria-hidden className="size-5" />
            Crear cliente
          </EnlaceBoton>
        }
      >
        Las cuentas de tus clientes. Cada cliente ve solo los equipos de sus empresas y define su contraseña con un
        enlace de invitación.
      </EncabezadoAdministracion>
      <div className="mt-6">
        {consulta.estado === 'cargando' && <CargaEnPagina texto="Cargando usuarios" />}
        {consulta.estado === 'error' && <ErrorEnPagina error={consulta.error} alReintentar={consulta.reintentar} />}
        {consulta.estado === 'lista' && <ListaUsuarios lista={consulta.datos} empresas={consulta.empresas} />}
      </div>
    </>
  )
}

function ListaUsuarios({ lista, empresas }: { lista: ListaPaginada<UsuarioAdministrado>; empresas: Empresa[] }) {
  const nombres = new Map(empresas.map((e) => [e.id, e.nombre]))
  if (lista.total === 0) {
    return (
      <EstadoVacio titulo="Todavía no hay usuarios">
        <p>Crea la cuenta de un cliente para que consulte los equipos de su empresa.</p>
      </EstadoVacio>
    )
  }
  return (
    <>
      <p className="text-secundario">
        {lista.total === 1 ? '1 usuario' : `${lista.total} usuarios`}
        {lista.total > lista.elementos.length && `; se muestran los primeros ${lista.elementos.length}`}.
      </p>
      <ul className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        {lista.elementos.map((usuario) => (
          <li key={usuario.id}>
            <Link to={rutaDe(usuario)} className={`flex h-full flex-col gap-1 p-4 hover:border-texto ${TARJETA}`}>
              <span className="text-lg font-semibold">{usuario.nombre}</span>
              {!usuario.datosBorradosEn && <span className="text-sm break-all text-secundario">{usuario.correo}</span>}
              <span className="text-sm text-secundario">
                {rolDe(usuario)}. {estadoDeCuenta(usuario)}.
              </span>
              {usuario.rol === 'cliente' && !usuario.datosBorradosEn && (
                <span className="text-sm text-secundario">
                  {usuario.empresaIds.length === 0
                    ? 'Sin empresa asignada.'
                    : usuario.empresaIds.map((id) => nombres.get(id) ?? 'Empresa desconocida').join(', ')}
                </span>
              )}
            </Link>
          </li>
        ))}
      </ul>
    </>
  )
}
