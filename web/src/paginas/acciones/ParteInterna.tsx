// La parte interna de un evento: notas, precio y minutos. Solo el admin la abre; el cliente nunca la pide (la API
// tampoco se la daría) y nunca sale en los PDF. Cada cambio es una versión nueva: la anterior se conserva.
import { useState } from 'react'
import { useLocation, useNavigate, useParams } from 'react-router'
import { pedir } from '../../api/cliente.ts'
import { guardarParteInterna, rutaFicha, rutaVersionesInternas } from '../../api/equipos.ts'
import type { Equipo, ParteInterna } from '../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../arranque/EnPagina.tsx'
import { Campo } from '../../componentes/Campo.tsx'
import { Columnas } from '../../componentes/Columnas.tsx'
import { AreaTexto } from '../../componentes/Controles.tsx'
import { Formulario } from '../../componentes/Formulario.tsx'
import { TARJETA } from '../../componentes/tarjeta.ts'
import { duracion, fechaHora, leerPesos, pesos } from '../../utilidades/formato.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { useFormulario } from '../../utilidades/useFormulario.ts'
import type { Visto } from '../../utilidades/vigencia.ts'
import { PaginaDeEquipo } from './PaginaDeEquipo.tsx'

const PRECIO_MAXIMO = 1_000_000_000
const MINUTOS_MAXIMOS = 100_000

export function PaginaParteInterna() {
  return (
    <PaginaDeEquipo titulo="Parte interna" soloAdmin>
      {(equipo) => <CargarVersiones equipo={equipo} />}
    </PaginaDeEquipo>
  )
}

function CargarVersiones({ equipo }: { equipo: Equipo }) {
  const { eventoId = '' } = useParams()
  const [consulta, reintentar] = useConsulta<ParteInterna[]>(rutaVersionesInternas(encodeURIComponent(eventoId)))
  if (consulta.estado === 'cargando') return <div className="mt-6"><CargaEnPagina texto="Cargando la parte interna" /></div>
  if (consulta.estado === 'error') {
    return (
      <div className="mt-6">
        <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
      </div>
    )
  }
  return <FormularioParteInterna equipo={equipo} eventoId={eventoId} guardadas={consulta.datos} />
}

function inicialDe(versiones: ParteInterna[]) {
  const vigente = versiones.at(-1)
  return {
    notas: vigente?.notas ?? '',
    precio: vigente?.precio == null ? '' : vigente.precio.toLocaleString('es-CO'),
    minutos: vigente?.minutosInvertidos == null ? '' : String(vigente.minutosInvertidos),
    motivoCambio: '',
  }
}

const describir = (v: ReturnType<typeof inicialDe>): Visto => ({
  notas: { nombre: 'Notas', valor: v.notas.trim() || '(vacío)' },
  precio: { nombre: 'Precio en pesos', valor: v.precio.trim() || '(vacío)' },
  minutos: { nombre: 'Minutos invertidos', valor: v.minutos.trim() || '(vacío)' },
})

function FormularioParteInterna({ equipo, eventoId, guardadas }: { equipo: Equipo; eventoId: string; guardadas: ParteInterna[] }) {
  const [versiones, setVersiones] = useState(guardadas)
  const navegar = useNavigate()
  const { state } = useLocation() as { state: { evento?: string } | null }
  const vigente = versiones.at(-1) ?? null
  const formulario = useFormulario({
    borrador: `interno:${eventoId}`,
    inicial: inicialDe(versiones),
    // Tiene su propia versión: 0 si todavía no hay ninguna guardada.
    vigencia: {
      version: vigente?.version ?? 0,
      describir,
      recargar: async () => {
        const nuevas = await pedir<ParteInterna[]>(rutaVersionesInternas(encodeURIComponent(eventoId)))
        setVersiones(nuevas)
        return { version: nuevas.at(-1)?.version ?? 0, inicial: inicialDe(nuevas) }
      },
    },
    validar: (v) => {
      const precio = v.precio.trim() ? leerPesos(v.precio) : null
      const minutos = v.minutos.trim()
      return {
        notas:
          !v.notas.trim() && !v.precio.trim() && !minutos
            ? 'Escribe al menos las notas, el precio o los minutos.'
            : v.notas.trim().length > 4000
              ? 'Debe tener como máximo 4000 caracteres.'
              : undefined,
        precio:
          v.precio.trim() && (precio === null || precio > PRECIO_MAXIMO)
            ? 'Escribe el precio en pesos, sin decimales. Por ejemplo, 180.000.'
            : undefined,
        minutos:
          minutos && !(/^\d+$/.test(minutos) && Number(minutos) <= MINUTOS_MAXIMOS)
            ? 'Escribe los minutos como un número entero, hasta 100.000.'
            : undefined,
        motivoCambio:
          vigente && !v.motivoCambio.trim()
            ? 'Escribe por qué cambia: la versión anterior se conserva.'
            : v.motivoCambio.trim().length > 500
              ? 'Debe tener como máximo 500 caracteres.'
              : undefined,
      }
    },
  })

  async function enviar() {
    const listo = await formulario.enviar(async (v, version) => {
      await guardarParteInterna(eventoId, {
        versionActual: version || null,
        notas: v.notas.trim() || null,
        precio: v.precio.trim() ? leerPesos(v.precio) : null,
        minutosInvertidos: v.minutos.trim() ? Number(v.minutos.trim()) : null,
        motivoCambio: v.motivoCambio.trim() || null,
      })
    })
    if (listo) navegar(rutaFicha(equipo), { state: { aviso: 'Guardaste la parte interna. Solo la ves tú.' } })
  }

  return (
    <>
      <p className="mt-6 max-w-prose">
        {state?.evento ? `${state.evento}. ` : ''}Solo la ves tú: el cliente nunca la ve, ni en la app ni en los PDF.
      </p>
      <Formulario
        formulario={formulario}
        alEnviar={enviar}
        textoEnviar={vigente ? 'Guardar cambios' : 'Guardar parte interna'}
        textoOcupado="Guardando…"
        cancelar={rutaFicha(equipo)}
      >
        <AreaTexto {...formulario.campo('notas')} etiqueta="Notas" opcional maxLength={4000} />
        <Columnas>
          <Campo {...formulario.campo('precio')} etiqueta="Precio en pesos" opcional inputMode="numeric" placeholder="180.000" maxLength={20} />
          <Campo {...formulario.campo('minutos')} etiqueta="Minutos invertidos" opcional inputMode="numeric" maxLength={6} />
        </Columnas>
        {vigente && (
          <AreaTexto
            {...formulario.campo('motivoCambio')}
            etiqueta="Por qué cambia"
            pista="La versión anterior se conserva con su fecha."
            maxLength={500}
            rows={2}
          />
        )}
      </Formulario>
      {versiones.length > 0 && <Versiones versiones={versiones} />}
    </>
  )
}

function Versiones({ versiones }: { versiones: ParteInterna[] }) {
  return (
    <section aria-labelledby="versiones" className="mt-12">
      <h2 id="versiones" className="text-xl font-semibold">
        Versiones guardadas
      </h2>
      <ol className="mt-3 grid gap-3">
        {[...versiones].reverse().map((version) => (
          <li key={version.id} className={`p-4 ${TARJETA}`}>
            <p className="text-sm text-secundario">
              Versión {version.version}, del <time dateTime={version.fecha}>{fechaHora(version.fecha)}</time>.
            </p>
            {version.motivoCambio && <p className="mt-1">Por qué cambió: {version.motivoCambio}</p>}
            <dl className="mt-2 grid gap-1">
              {version.precio != null && <Dato nombre="Precio">{pesos(version.precio)}</Dato>}
              {version.minutosInvertidos != null && <Dato nombre="Minutos">{duracion(version.minutosInvertidos)}</Dato>}
              {version.notas && <Dato nombre="Notas">{version.notas}</Dato>}
            </dl>
          </li>
        ))}
      </ol>
    </section>
  )
}

function Dato({ nombre, children }: { nombre: string; children: string }) {
  return (
    <div className="flex flex-wrap gap-x-2">
      <dt className="text-secundario">{nombre}:</dt>
      <dd className="whitespace-pre-line break-words">{children}</dd>
    </div>
  )
}
