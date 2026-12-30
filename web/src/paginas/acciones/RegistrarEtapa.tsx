// La etapa que sigue del servicio abierto: Diagnóstico, Tratamiento (con sus cambios de componente) o Entrega. Las
// etapas solo avanzan; la API rechaza una fuera de orden.
import { ChevronDown, Plus, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { registrarEtapa, rutaFicha, rutaLista, rutaServicio } from '../../api/equipos.ts'
import type { ClaseCambio } from '../../api/contrato.gen.ts'
import type { CampoFicha, Equipo, ListaPaginada, Servicio } from '../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../arranque/EnPagina.tsx'
import { Aviso } from '../../componentes/Aviso.tsx'
import { Boton, EnlaceBoton } from '../../componentes/Boton.tsx'
import { Campo } from '../../componentes/Campo.tsx'
import { Columnas } from '../../componentes/Columnas.tsx'
import { AreaTexto, Opciones, Seleccion } from '../../componentes/Controles.tsx'
import { Formulario } from '../../componentes/Formulario.tsx'
import { TARJETA } from '../../componentes/tarjeta.ts'
import { conServicioAbierto, NOMBRE_ALMACENAMIENTO, NOMBRE_ETAPA, nombreCampo, numeroOrden, SIGUIENTE_ETAPA } from '../../utilidades/formato.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { idDeCampo, useFormulario, type Errores } from '../../utilidades/useFormulario.ts'
import { vigenciaDelEquipo } from './datosDelEquipo.ts'
import { PaginaDeEquipo, type RecargarEquipo } from './PaginaDeEquipo.tsx'

const LARGO = 4000
const MEDIO = 500
const MAXIMO_CAMBIOS = 20

export function PaginaRegistrarEtapa() {
  return (
    <PaginaDeEquipo
      titulo="Servicio en curso"
      soloAdmin
      // Uno de baja sí: el técnico pudo darlo de baja con el servicio abierto.
      noDisponible={(equipo) =>
        equipo.estado === 'activo' || equipo.estado === 'de_baja' ? null : 'Este equipo no está activo: no tiene un servicio en curso.'
      }
    >
      {(equipo, recargar) =>
        conServicioAbierto(equipo) ? (
          <CargarServicio equipo={equipo} recargar={recargar} id={equipo.ultimoServicio!.id} />
        ) : (
          <SinServicioEnCurso equipo={equipo} />
        )
      }
    </PaginaDeEquipo>
  )
}

function SinServicioEnCurso({ equipo }: { equipo: Equipo }) {
  return (
    <div className="mt-6 space-y-4">
      <Aviso tipo="informacion">Este equipo no tiene un servicio en curso. Ábrelo desde la ficha.</Aviso>
      <EnlaceBoton a={rutaFicha(equipo)} variante="secundario">
        Volver a la ficha
      </EnlaceBoton>
    </div>
  )
}

function CargarServicio({ equipo, recargar, id }: { equipo: Equipo; recargar: RecargarEquipo; id: string }) {
  const [carga, reintentar] = useConsulta<Servicio>(rutaServicio(id))

  if (carga.estado === 'cargando') return <div className="mt-6"><CargaEnPagina texto="Buscando el servicio en curso" /></div>
  if (carga.estado === 'error') {
    return (
      <div className="mt-6">
        <ErrorEnPagina error={carga.error} alReintentar={reintentar} />
      </div>
    )
  }
  const servicio = carga.datos
  const etapa = SIGUIENTE_ETAPA[servicio.etapaActual]?.etapa
  // Pudo cerrarse en otra pestaña mientras se abría esta.
  if (!etapa) return <SinServicioEnCurso equipo={equipo} />
  return (
    <>
      <p className="mt-6 max-w-prose">
        Servicio N.º {numeroOrden(servicio.numeroOrden)}, en la etapa {NOMBRE_ETAPA[servicio.etapaActual]}. Lo que busca
        el cliente: {servicio.loQueBuscaCliente}
      </p>
      <h2 className="mt-8 text-2xl font-semibold">{NOMBRE_ETAPA[etapa]}</h2>
      {etapa === 'diagnostico' && <FormularioDiagnostico equipo={equipo} servicio={servicio} />}
      {etapa === 'tratamiento' && <FormularioTratamiento equipo={equipo} recargar={recargar} servicio={servicio} />}
      {etapa === 'entrega' && <FormularioEntrega equipo={equipo} servicio={servicio} />}
    </>
  )
}

function textoObligatorio(valor: string, vacio: string, max = LARGO, min = 5): string | undefined {
  const texto = valor.trim()
  if (!texto) return vacio
  if (texto.length < min || texto.length > max) return `Debe tener entre ${min} y ${max} caracteres.`
  return undefined
}

const textoOpcional = (valor: string, max = LARGO) =>
  valor.trim().length > max ? `Debe tener como máximo ${max} caracteres.` : undefined

const opcional = (valor: string) => valor.trim() || null

/** Al registrar una etapa, la ficha vuelve con el aviso y el servicio actualizado. */
function useAlTerminar(equipo: Equipo) {
  const navegar = useNavigate()
  return (aviso: string) => navegar(rutaFicha(equipo), { state: { aviso } })
}

function FormularioDiagnostico({ equipo, servicio }: { equipo: Equipo; servicio: Servicio }) {
  const terminar = useAlTerminar(equipo)
  const formulario = useFormulario({
    borrador: `etapa:${servicio.id}:diagnostico`,
    inicial: { diagnostico: '', solucionPropuesta: '', observacion: '' },
    secciones: ['diagnostico'],
    validar: (v) => ({
      diagnostico: textoObligatorio(v.diagnostico, 'Escribe el diagnóstico.'),
      solucionPropuesta: textoObligatorio(v.solucionPropuesta, 'Escribe la solución que propones.'),
      observacion: textoOpcional(v.observacion),
    }),
  })

  async function enviar() {
    const listo = await formulario.enviar(async (v) => {
      await registrarEtapa(servicio, {
        diagnostico: { diagnostico: v.diagnostico.trim(), solucionPropuesta: v.solucionPropuesta.trim(), observacion: opcional(v.observacion) },
      })
    })
    if (listo) terminar('Registraste el diagnóstico. El servicio pasó a la etapa Diagnóstico.')
  }

  return (
    <Formulario formulario={formulario} alEnviar={enviar} textoEnviar="Registrar diagnóstico" textoOcupado="Registrando…" cancelar={rutaFicha(equipo)}>
      <AreaTexto {...formulario.campo('diagnostico')} etiqueta="Diagnóstico" pista="Qué encontraste. El cliente lo lee en la orden y en la ficha." maxLength={LARGO} />
      <AreaTexto {...formulario.campo('solucionPropuesta')} etiqueta="Solución propuesta" maxLength={LARGO} />
      <AreaTexto {...formulario.campo('observacion')} etiqueta="Observación" opcional maxLength={LARGO} rows={3} />
    </Formulario>
  )
}

function FormularioEntrega({ equipo, servicio }: { equipo: Equipo; servicio: Servicio }) {
  const terminar = useAlTerminar(equipo)
  const formulario = useFormulario({
    borrador: `etapa:${servicio.id}:entrega`,
    inicial: { observacion: '' },
    secciones: ['entrega'],
    validar: (v) => ({ observacion: textoOpcional(v.observacion) }),
  })

  async function enviar() {
    const listo = await formulario.enviar(async (v) => {
      await registrarEtapa(servicio, { entrega: { observacion: opcional(v.observacion) } })
    })
    if (listo) terminar(`Registraste la entrega. El servicio N.º ${numeroOrden(servicio.numeroOrden)} quedó cerrado.`)
  }

  return (
    <>
      <p className="mt-2 max-w-prose text-secundario">
        Al registrar la entrega, el servicio se cierra y la orden sale con el sello ENTREGADO.
      </p>
      <Formulario formulario={formulario} alEnviar={enviar} textoEnviar="Registrar entrega" textoOcupado="Registrando…" cancelar={rutaFicha(equipo)}>
        <AreaTexto
          {...formulario.campo('observacion')}
          etiqueta="Observación de la entrega"
          pista="Por ejemplo, cómo queda el equipo o qué recomendaste."
          opcional
          maxLength={LARGO}
        />
      </Formulario>
    </>
  )
}

interface CambioBorrador {
  clase: string
  componente: string
  antes: string
  despues: string
  campoFicha: string
  valorFicha: string
  equipoOrigenId: string
  equipoDestinoId: string
}

const CAMBIO_VACIO: CambioBorrador = {
  // Casi todos son de una pieza. La opción va siempre a la vista: un cambio mal clasificado no se puede borrar.
  clase: 'hardware',
  componente: '',
  antes: '',
  despues: '',
  campoFicha: '',
  valorFicha: '',
  equipoOrigenId: '',
  equipoDestinoId: '',
}

const CAMPOS_FICHA: readonly CampoFicha[] = [
  'procesador',
  'ram_gb',
  'almacenamiento_tipo',
  'almacenamiento_gb',
  'sistema_operativo',
  'version_so',
  'placa_base',
  'grafica',
  'fuente',
  'red',
  'perifericos',
  'software_principal',
  'antivirus',
]

const NUMERICOS: Partial<Record<CampoFicha, [number, number]>> = { ram_gb: [1, 4096], almacenamiento_gb: [1, 1_000_000] }

function validarCambio(cambio: CambioBorrador, i: number): Errores {
  const errores: Errores = {}
  const clave = (campo: string) => `cambios.${i}.${campo}`
  if (!cambio.clase) errores[clave('clase')] = 'Elige si el cambio es de hardware o de software.'
  errores[clave('componente')] = textoObligatorio(cambio.componente, 'Escribe qué componente cambió.', 200, 2)
  if (!cambio.antes.trim() && !cambio.despues.trim()) errores[clave('antes')] = 'Escribe lo que había, lo que quedó o las dos cosas.'
  else errores[clave('antes')] = textoOpcional(cambio.antes, MEDIO)
  errores[clave('despues')] = textoOpcional(cambio.despues, MEDIO)
  const campo = cambio.campoFicha as CampoFicha | ''
  if (campo) {
    const valor = cambio.valorFicha.trim()
    const rango = NUMERICOS[campo]
    if (!valor) errores[clave('valorFicha')] = 'Escribe cómo queda ese dato en la ficha.'
    else if (rango && !(/^\d+$/.test(valor) && Number(valor) >= rango[0] && Number(valor) <= rango[1])) {
      errores[clave('valorFicha')] = `Escribe un número entero entre ${rango[0]} y ${rango[1].toLocaleString('es-CO')}, en GB.`
    } else errores[clave('valorFicha')] = textoOpcional(valor, MEDIO)
  }
  return errores
}

/** Los otros equipos de la empresa entre los que pudo pasar una pieza. Uno sin confirmar no cuenta. */
function useOtrosEquipos(equipo: Equipo): Equipo[] {
  const [consulta] = useConsulta<ListaPaginada<Equipo>>(rutaLista({ empresaId: equipo.empresaId, tamano: 100 }))
  if (consulta.estado !== 'lista') return []
  return consulta.datos.elementos.filter((e) => e.id !== equipo.id && (e.estado === 'activo' || e.estado === 'de_baja'))
}

const TRATAMIENTO_VACIO = { loQueSeHizo: '', motivo: '', observacion: '', cambios: [] as CambioBorrador[] }

function FormularioTratamiento({ equipo, recargar, servicio }: { equipo: Equipo; recargar: RecargarEquipo; servicio: Servicio }) {
  const otros = useOtrosEquipos(equipo)
  const terminar = useAlTerminar(equipo)
  const formulario = useFormulario({
    borrador: `etapa:${servicio.id}:tratamiento`,
    inicial: TRATAMIENTO_VACIO,
    // Es la única etapa que cambia la ficha: no puede hacerlo sobre una que ya no es la que se ve.
    vigencia: vigenciaDelEquipo(equipo, recargar, () => TRATAMIENTO_VACIO, {
      impide: ({ ultimoServicio }) =>
        ultimoServicio?.id === servicio.id && ultimoServicio.etapa === 'diagnostico'
          ? null
          : 'El tratamiento de este servicio ya se registró. Si algo quedó mal, corrígelo desde la línea de vida.',
    }),
    secciones: ['tratamiento'],
    validar: (v) => ({
      loQueSeHizo: textoObligatorio(v.loQueSeHizo, 'Escribe lo que se hizo.'),
      motivo: textoObligatorio(v.motivo, 'Escribe por qué se hizo.'),
      observacion: textoOpcional(v.observacion),
      ...Object.assign({}, ...v.cambios.map(validarCambio)),
    }),
  })
  const cambios = formulario.valores.cambios

  function cambiarCambio(i: number, campo: keyof CambioBorrador, valor: string) {
    const nuevos = cambios.map((c, j) => (j === i ? { ...c, [campo]: valor, ...(campo === 'campoFicha' ? { valorFicha: '' } : {}) } : c))
    formulario.cambiar('cambios', nuevos)
    const clave = `cambios.${i}.${campo}`
    if (formulario.errores[clave]) {
      formulario.setErrores((e) => ({ ...e, [clave]: validarCambio(nuevos[i]!, i)[clave] }))
    }
  }

  function agregar() {
    formulario.cambiar('cambios', [...cambios, { ...CAMBIO_VACIO }])
    // El foco va al primer control del cambio nuevo.
    requestAnimationFrame(() => document.getElementById(`cambios-${cambios.length}-componente`)?.focus())
  }

  function quitar(i: number) {
    formulario.cambiar('cambios', cambios.filter((_, j) => j !== i))
    // Los errores de los cambios se renumeran: se vuelven a calcular al enviar.
    formulario.setErrores((e) => Object.fromEntries(Object.entries(e).filter(([clave]) => !clave.startsWith('cambios.'))))
    document.getElementById('agregar-cambio')?.focus()
  }

  async function enviar() {
    const listo = await formulario.enviar(async (v, versionEquipo) => {
      await registrarEtapa(servicio, {
        tratamiento: {
          versionEquipo,
          loQueSeHizo: v.loQueSeHizo.trim(),
          motivo: v.motivo.trim(),
          observacion: opcional(v.observacion),
          cambios: v.cambios.map((c) => ({
            clase: c.clase as ClaseCambio,
            componente: c.componente.trim(),
            antes: opcional(c.antes),
            despues: opcional(c.despues),
            campoFicha: (c.campoFicha as CampoFicha) || null,
            valorFicha: c.campoFicha ? c.valorFicha.trim() : null,
            // Solo una pieza se mueve entre equipos; un programa, no.
            equipoOrigenId: (c.clase === 'hardware' && c.equipoOrigenId) || null,
            equipoDestinoId: (c.clase === 'hardware' && c.equipoDestinoId) || null,
          })),
        },
      })
    })
    if (listo) {
      terminar(avisoDeTratamiento(cambios.length))
    }
  }

  return (
    <Formulario formulario={formulario} alEnviar={enviar} textoEnviar="Registrar tratamiento" textoOcupado="Registrando…" cancelar={rutaFicha(equipo)}>
      <AreaTexto {...formulario.campo('loQueSeHizo')} etiqueta="Lo que se hizo" maxLength={LARGO} />
      <Columnas>
        <AreaTexto {...formulario.campo('motivo')} etiqueta="Por qué se hizo" maxLength={LARGO} />
        <AreaTexto {...formulario.campo('observacion')} etiqueta="Observación" opcional maxLength={LARGO} />
      </Columnas>

      <fieldset className="space-y-4">
        <legend className="text-xl font-semibold">Cambios de componente</legend>
        <p className="text-secundario">
          Si cambiaste una pieza o un programa, regístralo: queda en la línea de vida y puede actualizar la ficha.
        </p>
        {cambios.map((cambio, i) => (
          <FormularioCambio
            key={i}
            numero={i}
            cambio={cambio}
            otros={otros}
            errores={formulario.errores}
            alCambiar={(campo, valor) => cambiarCambio(i, campo, valor)}
            alQuitar={() => quitar(i)}
          />
        ))}
        {cambios.length < MAXIMO_CAMBIOS ? (
          <Boton id="agregar-cambio" variante="secundario" onClick={agregar}>
            <Plus aria-hidden className="size-5" />
            Agregar cambio de componente
          </Boton>
        ) : (
          <p className="text-secundario">Llegaste al máximo de {MAXIMO_CAMBIOS} cambios en un tratamiento.</p>
        )}
      </fieldset>
    </Formulario>
  )
}

function avisoDeTratamiento(cantidad: number): string {
  if (cantidad === 0) return 'Registraste el tratamiento. El servicio pasó a la etapa Tratamiento.'
  return cantidad === 1
    ? 'Registraste el tratamiento con un cambio de componente. El servicio pasó a la etapa Tratamiento.'
    : `Registraste el tratamiento con ${cantidad} cambios de componente. El servicio pasó a la etapa Tratamiento.`
}

interface PropsCambio {
  numero: number
  cambio: CambioBorrador
  otros: Equipo[]
  errores: Errores
  alCambiar: (campo: keyof CambioBorrador, valor: string) => void
  alQuitar: () => void
}

/** Lo que casi nunca se toca de un cambio: va plegado, con un resumen a la vista. */
const MAS_DATOS = ['campoFicha', 'valorFicha', 'equipoOrigenId', 'equipoDestinoId'] as const

function resumenDelCambio(cambio: CambioBorrador, otros: Equipo[]): string {
  const campo = cambio.campoFicha as CampoFicha | ''
  const codigo = (id: string) => otros.find((e) => e.id === id)?.codigoQr
  const origen = cambio.clase === 'hardware' ? codigo(cambio.equipoOrigenId) : undefined
  const destino = cambio.clase === 'hardware' ? codigo(cambio.equipoDestinoId) : undefined
  return [
    campo ? `Actualiza ${nombreCampo(campo)} en la ficha.` : 'No cambia la ficha.',
    origen && `La pieza salió de ${origen}.`,
    destino && `La retirada fue a ${destino}.`,
  ]
    .filter(Boolean)
    .join(' ')
}

function FormularioCambio({ numero, cambio, otros, errores, alCambiar, alQuitar }: PropsCambio) {
  const id = (campo: string) => idDeCampo(`cambios.${numero}.${campo}`)
  const error = (campo: string) => errores[`cambios.${numero}.${campo}`]
  const campoFicha = cambio.campoFicha as CampoFicha | ''
  const [abierto, setAbierto] = useState(false)
  // Un error ahí adentro no puede quedar escondido.
  if (!abierto && MAS_DATOS.some((campo) => error(campo))) setAbierto(true)
  const equipos = otros.map((e) => ({ valor: e.id, texto: `${e.codigoQr}, ${e.marca} ${e.modelo}` }))
  return (
    <section aria-label={`Cambio ${numero + 1}`} className={`space-y-4 p-4 ${TARJETA}`}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="font-semibold">Cambio {numero + 1}</h3>
        <Boton variante="secundario" onClick={alQuitar} aria-label={`Quitar el cambio ${numero + 1}`}>
          <Trash2 aria-hidden className="size-5" />
          Quitar
        </Boton>
      </div>
      <Opciones
        id={id('clase')}
        etiqueta="Clase"
        valor={cambio.clase}
        alCambiar={(v) => alCambiar('clase', v)}
        error={error('clase')}
        opciones={[
          { valor: 'hardware', texto: 'Hardware' },
          { valor: 'software', texto: 'Software' },
        ]}
      />
      <Campo id={id('componente')} etiqueta="Componente" pista="Por ejemplo, memoria RAM o sistema operativo." valor={cambio.componente} alCambiar={(v) => alCambiar('componente', v)} error={error('componente')} maxLength={200} />
      <Columnas>
        <Campo id={id('antes')} etiqueta="Lo que había" valor={cambio.antes} alCambiar={(v) => alCambiar('antes', v)} error={error('antes')} maxLength={MEDIO} />
        <Campo id={id('despues')} etiqueta="Lo que quedó" valor={cambio.despues} alCambiar={(v) => alCambiar('despues', v)} error={error('despues')} maxLength={MEDIO} />
      </Columnas>
      <div>
        <button
          type="button"
          aria-expanded={abierto}
          aria-controls={id('mas')}
          onClick={() => setAbierto((valor) => !valor)}
          className="flex min-h-12 w-full items-center justify-between gap-3 text-left"
        >
          <span>
            <span className="block font-semibold">Más datos</span>{' '}
            <span className="block text-sm text-secundario">{resumenDelCambio(cambio, otros)}</span>
          </span>
          <ChevronDown aria-hidden className={`size-5 shrink-0 text-secundario ${abierto ? 'rotate-180' : ''}`} />
        </button>
        <div id={id('mas')} hidden={!abierto} className="mt-3 space-y-4">
          <Seleccion
            id={id('campoFicha')}
            etiqueta="Actualizar la ficha"
            opcional
            pista="Si el cambio modifica un dato de la ficha técnica, elige cuál."
            valor={cambio.campoFicha}
            alCambiar={(v) => alCambiar('campoFicha', v)}
            vacia="No cambia la ficha"
            opciones={CAMPOS_FICHA.map((c) => ({ valor: c, texto: nombreCampo(c) }))}
            error={error('campoFicha')}
          />
          {campoFicha === 'almacenamiento_tipo' && (
            <Seleccion
              id={id('valorFicha')}
              etiqueta="Tipo de almacenamiento nuevo"
              valor={cambio.valorFicha}
              alCambiar={(v) => alCambiar('valorFicha', v)}
              vacia="Elige el tipo"
              opciones={Object.entries(NOMBRE_ALMACENAMIENTO).map(([valor, texto]) => ({ valor, texto }))}
              error={error('valorFicha')}
            />
          )}
          {campoFicha && campoFicha !== 'almacenamiento_tipo' && (
            <Campo
              id={id('valorFicha')}
              etiqueta={`${nombreCampo(campoFicha)} en la ficha`}
              pista={NUMERICOS[campoFicha] ? 'En GB, solo el número.' : undefined}
              inputMode={NUMERICOS[campoFicha] ? 'numeric' : undefined}
              valor={cambio.valorFicha}
              alCambiar={(v) => alCambiar('valorFicha', v)}
              error={error('valorFicha')}
              maxLength={MEDIO}
            />
          )}
          {cambio.clase === 'hardware' && equipos.length > 0 && (
            <Columnas>
              <Seleccion
                id={id('equipoOrigenId')}
                etiqueta="La pieza nueva salió de"
                opcional
                pista="Solo si venía de otro equipo de la empresa."
                valor={cambio.equipoOrigenId}
                alCambiar={(v) => alCambiar('equipoOrigenId', v)}
                vacia="Ningún otro equipo"
                opciones={equipos}
                error={error('equipoOrigenId')}
              />
              <Seleccion
                id={id('equipoDestinoId')}
                etiqueta="La pieza retirada fue a"
                opcional
                pista="Solo si quedó en otro equipo de la empresa."
                valor={cambio.equipoDestinoId}
                alCambiar={(v) => alCambiar('equipoDestinoId', v)}
                vacia="Ningún otro equipo"
                opciones={equipos}
                error={error('equipoDestinoId')}
              />
            </Columnas>
          )}
        </div>
      </div>
    </section>
  )
}
