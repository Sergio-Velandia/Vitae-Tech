import { useState, type FormEvent } from 'react'
import { asignarEmpresa, quitarEmpresa } from '../../../api/administracion.ts'
import type { Empresa, UsuarioAdministrado } from '../../../api/tipos.ts'
import { Aviso } from '../../../componentes/Aviso.tsx'
import { Boton } from '../../../componentes/Boton.tsx'
import { Seleccion } from '../../../componentes/Controles.tsx'
import { mensajeDeFallo } from './comun.ts'

export function Membresias({ usuario, empresas, alCambiar }: { usuario: UsuarioAdministrado; empresas: Empresa[]; alCambiar: (ids: string[]) => void }) {
  const [elegida, setElegida] = useState('')
  const [ocupada, setOcupada] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const porId = new Map(empresas.map((e) => [e.id, e]))
  const disponibles = empresas.filter((e) => e.activa && !usuario.empresaIds.includes(e.id))

  async function asignar(evento: FormEvent) {
    evento.preventDefault()
    if (!elegida) {
      setError('Elige la empresa que quieres asignar.')
      return
    }
    setOcupada(elegida)
    setError(null)
    try {
      await asignarEmpresa(usuario.id, elegida)
      alCambiar([...usuario.empresaIds, elegida])
      setElegida('')
    } catch (fallo) {
      setError(mensajeDeFallo(fallo, 'asignó la empresa'))
    } finally {
      setOcupada(null)
    }
  }

  async function quitar(id: string) {
    setOcupada(id)
    setError(null)
    try {
      await quitarEmpresa(usuario.id, id)
      alCambiar(usuario.empresaIds.filter((otra) => otra !== id))
    } catch (fallo) {
      setError(mensajeDeFallo(fallo, 'quitó la empresa'))
    } finally {
      setOcupada(null)
    }
  }

  return (
    <>
      <p className="text-secundario">Ve los equipos de estas empresas. Quitar una le cierra el acceso a sus equipos desde ya.</p>
      {usuario.empresaIds.length === 0 ? (
        <p className="mt-3">Todavía no tiene empresas.</p>
      ) : (
        <ul className="mt-3 grid gap-2">
          {usuario.empresaIds.map((id) => {
            const empresa = porId.get(id)
            return (
              <li key={id} className="flex flex-wrap items-center justify-between gap-2 rounded-md border border-borde/50 p-3">
                <span>
                  {empresa?.nombre ?? 'Empresa desconocida'}
                  {empresa && !empresa.activa && <span className="text-secundario">, inactiva</span>}
                </span>
                <Boton
                  variante="secundario"
                  ocupado={ocupada === id}
                  textoOcupado="Quitando…"
                  aria-label={`Quitar ${empresa?.nombre ?? 'la empresa'}`}
                  onClick={() => void quitar(id)}
                >
                  Quitar
                </Boton>
              </li>
            )
          })}
        </ul>
      )}
      {disponibles.length > 0 && (
        <form onSubmit={(evento) => void asignar(evento)} className="mt-4 flex flex-wrap items-end gap-3">
          <div className="min-w-0 flex-1 basis-60">
            <Seleccion
              id="empresa-nueva"
              etiqueta="Asignar otra empresa"
              valor={elegida}
              alCambiar={setElegida}
              vacia="Elige la empresa"
              opciones={disponibles.map((e) => ({ valor: e.id, texto: e.nombre }))}
            />
          </div>
          <Boton type="submit" variante="secundario" ocupado={ocupada === elegida && elegida !== ''} textoOcupado="Asignando…">
            Asignar empresa
          </Boton>
        </form>
      )}
      <Aviso>{error}</Aviso>
    </>
  )
}
