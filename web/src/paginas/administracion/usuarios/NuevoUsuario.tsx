// La app solo crea clientes y nunca pone contraseñas: cada persona define la suya con el enlace de invitación.
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { asignarEmpresa, crearCliente, rutaEmpresas } from '../../../api/administracion.ts'
import type { Empresa, ListaPaginada, UsuarioAdministrado } from '../../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../../arranque/EnPagina.tsx'
import { Campo } from '../../../componentes/Campo.tsx'
import { Columnas } from '../../../componentes/Columnas.tsx'
import { Casilla } from '../../../componentes/Controles.tsx'
import { Formulario } from '../../../componentes/Formulario.tsx'
import { useConsulta } from '../../../utilidades/useConsulta.ts'
import { useFormulario } from '../../../utilidades/useFormulario.ts'
import { EncabezadoDetalle } from '../comun.tsx'
import { LISTA, rutaDe, validarDatos } from './comun.ts'

/** Casillas para elegir varias empresas. No van al borrador: son pocas y se ven de un vistazo. */
function Casillas({ empresas, elegidas, alCambiar }: { empresas: Empresa[]; elegidas: string[]; alCambiar: (ids: string[]) => void }) {
  return (
    <fieldset>
      <legend className="font-semibold">
        Empresas <span className="font-normal text-secundario">(opcional)</span>
      </legend>
      <p id="empresas-pista" className="text-sm text-secundario">
        Las que puede consultar. Sin al menos una activa no podrás enviarle el enlace de invitación.
      </p>
      {empresas.length === 0 ? (
        <p className="mt-2 text-secundario">No hay empresas activas. Crea una primero.</p>
      ) : (
        <div className="mt-2 grid gap-2">
          {empresas.map((empresa) => (
            <label key={empresa.id} className="flex min-h-11 cursor-pointer items-center gap-3 rounded-md border border-borde bg-panel px-3 has-checked:border-acento">
              <input
                type="checkbox"
                className="size-5 accent-acento"
                checked={elegidas.includes(empresa.id)}
                aria-describedby="empresas-pista"
                onChange={(evento) =>
                  alCambiar(evento.target.checked ? [...elegidas, empresa.id] : elegidas.filter((id) => id !== empresa.id))
                }
              />
              {empresa.nombre}
            </label>
          ))}
        </div>
      )}
    </fieldset>
  )
}

export function PaginaNuevoUsuario() {
  const [consulta, reintentar] = useConsulta<ListaPaginada<Empresa>>(rutaEmpresas())
  return (
    <>
      <EncabezadoDetalle volver={LISTA} textoVolver="Usuarios" titulo="Crear cliente">
        La cuenta se crea sin contraseña. Después genera su enlace de invitación para que la defina.
      </EncabezadoDetalle>
      {consulta.estado === 'cargando' && (
        <div className="mt-6">
          <CargaEnPagina texto="Cargando empresas" />
        </div>
      )}
      {consulta.estado === 'error' && (
        <div className="mt-6">
          <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
        </div>
      )}
      {consulta.estado === 'lista' && <FormularioNuevoCliente empresas={consulta.datos.elementos.filter((e) => e.activa)} />}
    </>
  )
}

const validar = (v: { nombre: string; correo: string; personaAutorizo: boolean }) => ({
  ...validarDatos(v),
  personaAutorizo: v.personaAutorizo ? undefined : 'Marca la casilla si la persona te autorizó. Si no, pregúntale antes de crear la cuenta.',
})

function FormularioNuevoCliente({ empresas }: { empresas: Empresa[] }) {
  const navegar = useNavigate()
  const [elegidas, setElegidas] = useState<string[]>([])
  const formulario = useFormulario({ borrador: 'nuevo-cliente', inicial: { nombre: '', correo: '', personaAutorizo: false }, validar })

  async function enviar() {
    let creado: UsuarioAdministrado | null = null
    const listo = await formulario.enviar(async (v) => {
      creado = await crearCliente(v.nombre.trim(), v.correo.trim())
    })
    if (!listo || !creado) return
    const usuario: UsuarioAdministrado = creado
    // La cuenta ya existe: si alguna empresa no se asigna, se dice en su página para asignarla desde ahí.
    const sinAsignar: string[] = []
    for (const id of elegidas) {
      try {
        await asignarEmpresa(usuario.id, id)
      } catch {
        sinAsignar.push(empresas.find((e) => e.id === id)?.nombre ?? id)
      }
    }
    const aviso =
      sinAsignar.length > 0
        ? `Creaste la cuenta de ${usuario.nombre}, pero no se asignó ${sinAsignar.join(', ')}. Asígnala aquí abajo.`
        : `Creaste la cuenta de ${usuario.nombre}. Ahora genera su enlace de invitación para que defina su contraseña.`
    navegar(rutaDe(usuario), { state: { aviso } })
  }

  return (
    <Formulario formulario={formulario} alEnviar={enviar} textoEnviar="Crear cliente" textoOcupado="Creando…" cancelar={LISTA}>
      <Columnas>
        <Campo {...formulario.campo('nombre')} etiqueta="Nombre completo" maxLength={200} autoComplete="off" />
        <Campo
          {...formulario.campo('correo')}
          etiqueta="Correo"
          pista="Con este correo inicia sesión. No se le envía nada: el enlace se lo compartes tú."
          tipo="email"
          maxLength={254}
          autoComplete="off"
          spellCheck={false}
        />
      </Columnas>
      <Casilla
        id="personaAutorizo"
        marcada={formulario.valores.personaAutorizo}
        alCambiar={(valor) => formulario.cambiar('personaAutorizo', valor)}
        error={formulario.errores.personaAutorizo}
      >
        Esta persona me autorizó a usar su nombre y su correo para crear su cuenta.
        <span className="block text-sm text-secundario">Al entrar por primera vez leerá el aviso de privacidad y decidirá si lo autoriza.</span>
      </Casilla>
      <Casillas empresas={empresas} elegidas={elegidas} alCambiar={setElegidas} />
    </Formulario>
  )
}
