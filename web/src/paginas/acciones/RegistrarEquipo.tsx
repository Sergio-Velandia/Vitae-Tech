// Alta de un equipo con su ficha técnica, en tres pasos. El técnico lo registra activo (y puede abrir su primer
// servicio); el cliente lo registra pendiente hasta que el técnico lo revise (RF-07).
import { useRef, useState } from 'react'
import { useNavigate } from 'react-router'
import { registrarEquipo, rutaFicha } from '../../api/equipos.ts'
import type { Empresa, ListaPaginada, TipoEquipo, Usuario } from '../../api/tipos.ts'
import { ErrorEnPagina } from '../../arranque/EnPagina.tsx'
import { Aviso } from '../../componentes/Aviso.tsx'
import { Boton } from '../../componentes/Boton.tsx'
import { Campo } from '../../componentes/Campo.tsx'
import { AreaTexto, Opciones, Seleccion } from '../../componentes/Controles.tsx'
import { Formulario } from '../../componentes/Formulario.tsx'
import { TituloPagina } from '../../componentes/Marcos.tsx'
import { useUsuario } from '../../sesion/contexto.ts'
import { NOMBRE_ALMACENAMIENTO, NOMBRE_ESTADO_FISICO, NOMBRE_TIPO_EQUIPO } from '../../utilidades/formato.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { useFormulario, type Errores } from '../../utilidades/useFormulario.ts'
import { useTitulo } from '../../utilidades/useTitulo.ts'

const INICIAL = {
  empresaId: '',
  tipo: '',
  marca: '',
  modelo: '',
  serial: '',
  codigoInterno: '',
  procesador: '',
  ramGb: '',
  almacenamientoTipo: '',
  almacenamientoGb: '',
  sistemaOperativo: '',
  versionSo: '',
  usoPrincipal: '',
  asignadoA: '',
  fechaCompra: '',
  garantiaHasta: '',
  placaBase: '',
  grafica: '',
  fuente: '',
  red: '',
  perifericos: '',
  estadoFisico: '',
  softwarePrincipal: '',
  antivirus: '',
  licenciasAlDia: '',
  ubicacion: '',
  horarioUso: '',
  loQueBuscaCliente: '',
}

type Valores = typeof INICIAL
type Clave = keyof Valores

const PASOS: { titulo: string; campos: Clave[] }[] = [
  { titulo: 'Identificación', campos: ['empresaId', 'tipo', 'marca', 'modelo', 'serial', 'codigoInterno'] },
  {
    titulo: 'Ficha técnica',
    campos: ['procesador', 'ramGb', 'almacenamientoTipo', 'almacenamientoGb', 'sistemaOperativo', 'versionSo', 'usoPrincipal', 'asignadoA'],
  },
  {
    titulo: 'Más datos',
    campos: [
      'fechaCompra',
      'garantiaHasta',
      'estadoFisico',
      'licenciasAlDia',
      'ubicacion',
      'horarioUso',
      'placaBase',
      'grafica',
      'fuente',
      'red',
      'perifericos',
      'softwarePrincipal',
      'antivirus',
      'loQueBuscaCliente',
    ],
  },
]

const CORTO = 200
const LARGO = 500

function obligatorio(valor: string, vacio: string, min: number, max: number): string | undefined {
  const texto = valor.trim()
  if (!texto) return vacio
  if (texto.length < min || texto.length > max) return `Debe tener entre ${min} y ${max} caracteres.`
  return undefined
}

const opcional = (valor: string, max = CORTO) => (valor.trim().length > max ? `Debe tener como máximo ${max} caracteres.` : undefined)

function entero(valor: string, vacio: string, maximo: number, ejemplo: string): string | undefined {
  const texto = valor.trim()
  if (!texto) return vacio
  if (!/^\d+$/.test(texto) || Number(texto) < 1 || Number(texto) > maximo) return `Escribe un número entero en GB, como ${ejemplo}.`
  return undefined
}

/** Hoy en Colombia, como "2026-12-20", para comparar con un campo de fecha. */
function hoyEnColombia(): string {
  return new Date(Date.now() - 5 * 3_600_000).toISOString().slice(0, 10)
}

function validar(v: Valores, esAdmin: boolean): Errores {
  const sinIdentificador = !v.serial.trim() && !v.codigoInterno.trim()
  return {
    empresaId: v.empresaId ? undefined : 'Elige la empresa dueña del equipo.',
    tipo: v.tipo ? undefined : 'Elige el tipo de equipo.',
    marca: obligatorio(v.marca, 'Escribe la marca.', 1, 100),
    modelo: obligatorio(v.modelo, 'Escribe el modelo.', 1, 100),
    serial: sinIdentificador ? 'Escribe el serial o, si el equipo no tiene uno visible, un código interno.' : opcional(v.serial, 100),
    codigoInterno: opcional(v.codigoInterno, 100),
    procesador: obligatorio(v.procesador, 'Escribe el procesador.', 2, CORTO),
    ramGb: entero(v.ramGb, 'Escribe la memoria RAM en GB.', 4096, '8 o 16'),
    almacenamientoTipo: v.almacenamientoTipo ? undefined : 'Elige el tipo de almacenamiento.',
    almacenamientoGb: entero(v.almacenamientoGb, 'Escribe la capacidad del almacenamiento en GB.', 1_000_000, '256 o 512'),
    sistemaOperativo: obligatorio(v.sistemaOperativo, 'Escribe el sistema operativo.', 2, CORTO),
    versionSo: obligatorio(v.versionSo, 'Escribe la versión del sistema operativo.', 1, CORTO),
    usoPrincipal: obligatorio(v.usoPrincipal, 'Escribe para qué se usa el equipo.', 2, CORTO),
    asignadoA: obligatorio(v.asignadoA, 'Escribe el área o el cargo que usa el equipo.', 2, CORTO),
    fechaCompra: v.fechaCompra && v.fechaCompra > hoyEnColombia() ? 'La fecha de compra no puede ser futura.' : undefined,
    garantiaHasta:
      v.garantiaHasta && v.fechaCompra && v.garantiaHasta < v.fechaCompra ? 'La garantía no puede terminar antes de la compra.' : undefined,
    placaBase: opcional(v.placaBase),
    grafica: opcional(v.grafica),
    fuente: opcional(v.fuente),
    red: opcional(v.red),
    perifericos: opcional(v.perifericos, LARGO),
    softwarePrincipal: opcional(v.softwarePrincipal, LARGO),
    antivirus: opcional(v.antivirus),
    ubicacion: opcional(v.ubicacion),
    horarioUso: opcional(v.horarioUso),
    loQueBuscaCliente:
      esAdmin && v.loQueBuscaCliente.trim() ? obligatorio(v.loQueBuscaCliente, '', 5, 4000) : undefined,
  }
}

const nulo = (texto: string) => texto.trim() || null

function cuerpo(v: Valores, esAdmin: boolean) {
  return {
    empresaId: v.empresaId,
    tipo: v.tipo,
    marca: v.marca.trim(),
    modelo: v.modelo.trim(),
    serial: nulo(v.serial),
    codigoInterno: nulo(v.codigoInterno),
    ficha: {
      procesador: v.procesador.trim(),
      ramGb: Number(v.ramGb),
      almacenamientoTipo: v.almacenamientoTipo,
      almacenamientoGb: Number(v.almacenamientoGb),
      sistemaOperativo: v.sistemaOperativo.trim(),
      versionSo: v.versionSo.trim(),
      usoPrincipal: v.usoPrincipal.trim(),
      asignadoA: v.asignadoA.trim(),
      fechaCompra: v.fechaCompra || null,
      garantiaHasta: v.garantiaHasta || null,
      placaBase: nulo(v.placaBase),
      grafica: nulo(v.grafica),
      fuente: nulo(v.fuente),
      red: nulo(v.red),
      perifericos: nulo(v.perifericos),
      estadoFisico: v.estadoFisico || null,
      softwarePrincipal: nulo(v.softwarePrincipal),
      antivirus: nulo(v.antivirus),
      licenciasAlDia: v.licenciasAlDia ? v.licenciasAlDia === 'si' : null,
      ubicacion: nulo(v.ubicacion),
      horarioUso: nulo(v.horarioUso),
    },
    ...(esAdmin && v.loQueBuscaCliente.trim() ? { loQueBuscaCliente: v.loQueBuscaCliente.trim() } : {}),
  }
}

export function PaginaRegistrarEquipo() {
  useTitulo('Registrar equipo')
  const usuario = useUsuario()
  return (
    <>
      <TituloPagina>Registrar equipo</TituloPagina>
      {usuario.rol === 'admin' ? (
        <EmpresasDelAdmin usuario={usuario} />
      ) : usuario.empresas.length === 0 ? (
        <div className="mt-6 max-w-2xl">
          <Aviso tipo="informacion">Tu cuenta todavía no tiene empresas. Pídele al técnico que te asigne la tuya.</Aviso>
        </div>
      ) : (
        <FormularioAlta usuario={usuario} empresas={usuario.empresas} />
      )}
    </>
  )
}

function EmpresasDelAdmin({ usuario }: { usuario: Usuario }) {
  const [consulta, reintentar] = useConsulta<ListaPaginada<Empresa>>('/api/empresas?tamano=100')
  if (consulta.estado === 'error') {
    return (
      <div className="mt-6">
        <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
      </div>
    )
  }
  const empresas = consulta.estado === 'lista' ? consulta.datos.elementos.filter((e) => e.activa) : null
  return <FormularioAlta usuario={usuario} empresas={empresas} />
}

interface PropsAlta {
  usuario: Usuario
  /** null mientras cargan (solo admin). */
  empresas: readonly Pick<Empresa, 'id' | 'nombre'>[] | null
}

function FormularioAlta({ usuario, empresas }: PropsAlta) {
  const navegar = useNavigate()
  const esAdmin = usuario.rol === 'admin'
  const [paso, setPaso] = useState(0)
  const titulo = useRef<HTMLHeadingElement>(null)
  const unaSola = !esAdmin && empresas?.length === 1 ? empresas[0] : null

  const formulario = useFormulario({
    borrador: 'alta-de-equipo',
    inicial: { ...INICIAL, empresaId: unaSola?.id ?? '' },
    validar: (v) => validar(v, esAdmin),
    secciones: ['ficha'],
    alHallarErrores: (claves) => {
      const conError = PASOS.findIndex((p) => p.campos.some((c) => claves.includes(c)))
      if (conError >= 0 && conError !== paso) setPaso(conError)
    },
  })

  function irA(nuevo: number) {
    setPaso(nuevo)
    setTimeout(() => titulo.current?.focus(), 0)
  }

  async function siguiente() {
    if (await formulario.enviar(null, PASOS[paso]!.campos)) irA(paso + 1)
  }

  async function enviar() {
    if (paso < PASOS.length - 1) return siguiente()
    let codigo = ''
    const listo = await formulario.enviar(async (v) => {
      codigo = (await registrarEquipo(cuerpo(v, esAdmin))).codigoQr
    })
    if (!listo) return
    const aviso = esAdmin
      ? formulario.valores.loQueBuscaCliente.trim()
        ? `Registraste el equipo ${codigo}. Su primer servicio quedó abierto en Ingreso.`
        : `Registraste el equipo ${codigo}. Ya está activo y su etiqueta está lista.`
      : `Registraste el equipo ${codigo}. Queda pendiente hasta que el técnico lo revise y lo confirme.`
    navegar(rutaFicha({ codigoQr: codigo }), { state: { aviso } })
  }

  const c = formulario.campo

  return (
    <Formulario
      formulario={formulario}
      alEnviar={enviar}
      textoEnviar={paso < PASOS.length - 1 ? `Siguiente: ${PASOS[paso + 1]!.titulo.toLowerCase()}` : 'Registrar equipo'}
      textoOcupado="Registrando…"
      cancelar="/equipos"
      antes={
        paso > 0 && (
          <Boton variante="secundario" onClick={() => irA(paso - 1)}>
            Paso anterior
          </Boton>
        )
      }
    >
      <p className="text-secundario" aria-live="polite">
        Paso {paso + 1} de {PASOS.length}
      </p>
      <h2 ref={titulo} tabIndex={-1} className="text-2xl font-semibold outline-none">
        {PASOS[paso]!.titulo}
      </h2>

      <div hidden={paso !== 0} className="space-y-6">
        {unaSola ? (
          <p>
            <span className="font-semibold">Empresa:</span> {unaSola.nombre}
          </p>
        ) : (
          <Seleccion
            {...c('empresaId')}
            etiqueta="Empresa"
            vacia={empresas ? 'Elige la empresa' : 'Cargando empresas…'}
            disabled={!empresas}
            opciones={(empresas ?? []).map((e) => ({ valor: e.id, texto: e.nombre }))}
          />
        )}
        <Opciones
          {...c('tipo')}
          etiqueta="Tipo de equipo"
          opciones={(Object.entries(NOMBRE_TIPO_EQUIPO) as [TipoEquipo, string][]).map(([valor, texto]) => ({ valor, texto }))}
        />
        <div className="grid gap-6 sm:grid-cols-2">
          <Campo {...c('marca')} etiqueta="Marca" maxLength={100} autoComplete="off" />
          <Campo {...c('modelo')} etiqueta="Modelo" maxLength={100} autoComplete="off" />
          <Campo
            {...c('serial')}
            etiqueta="Serial"
            pista="Está en la etiqueta del fabricante, debajo o detrás del equipo."
            maxLength={100}
            autoComplete="off"
            spellCheck={false}
            className="font-mono"
          />
          <Campo
            {...c('codigoInterno')}
            etiqueta="Código interno"
            pista="Solo si no tiene serial visible."
            opcional
            maxLength={100}
            autoComplete="off"
            spellCheck={false}
          />
        </div>
      </div>

      <div hidden={paso !== 1} className="space-y-6">
        <p className="max-w-prose text-secundario">
          Nunca escribas claves de licencia ni contraseñas: Vitae Tech no las guarda.
        </p>
        <div className="grid gap-6 sm:grid-cols-2">
          <Campo {...c('procesador')} etiqueta="Procesador" maxLength={CORTO} />
          <Campo {...c('ramGb')} etiqueta="Memoria RAM en GB" inputMode="numeric" maxLength={4} />
          <Seleccion
            {...c('almacenamientoTipo')}
            etiqueta="Tipo de almacenamiento"
            vacia="Elige el tipo"
            opciones={Object.entries(NOMBRE_ALMACENAMIENTO).map(([valor, texto]) => ({ valor, texto }))}
          />
          <Campo {...c('almacenamientoGb')} etiqueta="Almacenamiento en GB" inputMode="numeric" maxLength={7} />
          <Campo {...c('sistemaOperativo')} etiqueta="Sistema operativo" maxLength={CORTO} />
          <Campo {...c('versionSo')} etiqueta="Versión del sistema" pista="Por ejemplo, 24H2." maxLength={CORTO} />
          <Campo {...c('usoPrincipal')} etiqueta="Uso principal" pista="Por ejemplo, contabilidad o recepción." maxLength={CORTO} />
          <Campo
            {...c('asignadoA')}
            etiqueta="Asignado a"
            pista="El área o el cargo; mejor que el nombre de una persona."
            maxLength={CORTO}
          />
        </div>
      </div>

      <div hidden={paso !== 2} className="space-y-6">
        <p className="max-w-prose text-secundario">Todo es opcional: completa lo que sepas.</p>
        <div className="grid gap-6 sm:grid-cols-2">
          <Campo {...c('fechaCompra')} etiqueta="Fecha de compra" tipo="date" opcional max={hoyEnColombia()} />
          <Campo {...c('garantiaHasta')} etiqueta="Garantía hasta" tipo="date" opcional />
          <Seleccion
            {...c('estadoFisico')}
            etiqueta="Estado físico"
            opcional
            vacia="Sin dato"
            opciones={Object.entries(NOMBRE_ESTADO_FISICO).map(([valor, texto]) => ({ valor, texto }))}
          />
          <Seleccion
            {...c('licenciasAlDia')}
            etiqueta="Licencias al día"
            opcional
            vacia="Sin dato"
            opciones={[
              { valor: 'si', texto: 'Sí' },
              { valor: 'no', texto: 'No' },
            ]}
          />
          <Campo {...c('ubicacion')} etiqueta="Ubicación" opcional maxLength={CORTO} />
          <Campo {...c('horarioUso')} etiqueta="Horario de uso" opcional maxLength={CORTO} />
          <Campo {...c('placaBase')} etiqueta="Placa base" opcional maxLength={CORTO} />
          <Campo {...c('grafica')} etiqueta="Gráfica" opcional maxLength={CORTO} />
          <Campo {...c('fuente')} etiqueta="Fuente de poder" opcional maxLength={CORTO} />
          <Campo {...c('red')} etiqueta="Red" opcional maxLength={CORTO} />
          <Campo {...c('antivirus')} etiqueta="Antivirus" opcional maxLength={CORTO} />
        </div>
        <AreaTexto {...c('perifericos')} etiqueta="Periféricos" opcional maxLength={LARGO} rows={2} />
        <AreaTexto {...c('softwarePrincipal')} etiqueta="Software principal" opcional maxLength={LARGO} rows={2} />
        {esAdmin && (
          <AreaTexto
            {...c('loQueBuscaCliente')}
            etiqueta="Lo que busca el cliente"
            pista="Si recibes el equipo para un servicio, escríbelo y el servicio se abre en Ingreso."
            opcional
            maxLength={4000}
          />
        )}
      </div>
    </Formulario>
  )
}
