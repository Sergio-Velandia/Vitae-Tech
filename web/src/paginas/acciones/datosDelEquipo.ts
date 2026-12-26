// Identificación y ficha técnica de un equipo como valores de formulario: el alta, la corrección de los datos y el
// ajuste al confirmar un pendiente usan los mismos campos, la misma validación y el mismo cuerpo para la API.
import type { DatosFicha, DatosIdentificacion } from '../../api/contrato.gen.ts'
import type { Equipo, EstadoFisico, TipoAlmacenamiento, TipoEquipo } from '../../api/tipos.ts'
import { NOMBRE_ESTADO, NOMBRE_ETAPA, nombreCampo, numeroOrden, siNo, valorCampo } from '../../utilidades/formato.ts'
import type { Errores } from '../../utilidades/useFormulario.ts'
import type { Vigencia, Visto } from '../../utilidades/vigencia.ts'
import type { RecargarEquipo } from './PaginaDeEquipo.tsx'

export const DATOS_VACIOS = {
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
}

export type DatosEquipo = typeof DATOS_VACIOS
export type CampoEquipo = keyof DatosEquipo

export const CAMPOS_IDENTIFICACION: CampoEquipo[] = ['tipo', 'marca', 'modelo', 'serial', 'codigoInterno']
export const CAMPOS_FICHA: CampoEquipo[] = [
  'procesador',
  'ramGb',
  'almacenamientoTipo',
  'almacenamientoGb',
  'sistemaOperativo',
  'versionSo',
  'usoPrincipal',
  'asignadoA',
]
export const CAMPOS_MAS_DATOS: CampoEquipo[] = [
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
]

export const CORTO = 200
export const LARGO = 500

const texto = (valor: string | null | undefined) => valor ?? ''

/** Lo que pide el alta del cliente. */
export const ALTA_DEL_CLIENTE = { empresaId: '', tipo: '', marca: '', modelo: '', serial: '', queLePasa: '' }

/** Los datos de un registro rechazado, para volver a registrarlo sin escribir todo otra vez. */
export const copiaParaElAlta = (equipo: Equipo): typeof ALTA_DEL_CLIENTE => ({
  empresaId: equipo.empresaId,
  tipo: equipo.tipo,
  marca: equipo.marca,
  modelo: equipo.modelo,
  serial: texto(equipo.serial),
  queLePasa: texto(equipo.queLePasa),
})

/** Si a un pendiente le falta algo que el técnico debe completar antes de confirmarlo. */
export const incompleto = (equipo: Pick<Equipo, 'ficha' | 'serial' | 'codigoInterno'>) =>
  equipo.ficha === null || (!equipo.serial && !equipo.codigoInterno)

/** Los datos vigentes de un equipo, para empezar a corregirlos o ajustarlos. */
export function datosDe(equipo: Equipo): DatosEquipo {
  const f = equipo.ficha
  return {
    tipo: equipo.tipo,
    marca: equipo.marca,
    modelo: equipo.modelo,
    serial: texto(equipo.serial),
    codigoInterno: texto(equipo.codigoInterno),
    procesador: texto(f?.procesador),
    ramGb: f ? String(f.ramGb) : '',
    almacenamientoTipo: texto(f?.almacenamientoTipo),
    almacenamientoGb: f ? String(f.almacenamientoGb) : '',
    sistemaOperativo: texto(f?.sistemaOperativo),
    versionSo: texto(f?.versionSo),
    usoPrincipal: texto(f?.usoPrincipal),
    asignadoA: texto(f?.asignadoA),
    fechaCompra: texto(f?.fechaCompra),
    garantiaHasta: texto(f?.garantiaHasta),
    placaBase: texto(f?.placaBase),
    grafica: texto(f?.grafica),
    fuente: texto(f?.fuente),
    red: texto(f?.red),
    perifericos: texto(f?.perifericos),
    estadoFisico: texto(f?.estadoFisico),
    softwarePrincipal: texto(f?.softwarePrincipal),
    antivirus: texto(f?.antivirus),
    licenciasAlDia: f?.licenciasAlDia == null ? '' : f.licenciasAlDia ? 'si' : 'no',
    ubicacion: texto(f?.ubicacion),
    horarioUso: texto(f?.horarioUso),
  }
}

function obligatorio(valor: string, vacio: string, min: number, max: number): string | undefined {
  const limpio = valor.trim()
  if (!limpio) return vacio
  if (limpio.length < min || limpio.length > max) return `Debe tener entre ${min} y ${max} caracteres.`
  return undefined
}

const opcional = (valor: string, max = CORTO) => (valor.trim().length > max ? `Debe tener como máximo ${max} caracteres.` : undefined)

function entero(valor: string, vacio: string, maximo: number, ejemplo: string): string | undefined {
  const limpio = valor.trim()
  if (!limpio) return vacio
  if (!/^\d+$/.test(limpio) || Number(limpio) < 1 || Number(limpio) > maximo) return `Escribe un número entero en GB, como ${ejemplo}.`
  return undefined
}

/** Hoy en Colombia, como "2026-12-20", para comparar con un campo de fecha. */
export function hoyEnColombia(): string {
  return new Date(Date.now() - 5 * 3_600_000).toISOString().slice(0, 10)
}

/** Los errores de la identificación y, si `conFicha`, de la ficha técnica. */
export function validarDatos(v: DatosEquipo, conFicha = true): Errores {
  const sinIdentificador = !v.serial.trim() && !v.codigoInterno.trim()
  const identificacion: Errores = {
    tipo: v.tipo ? undefined : 'Elige el tipo de equipo.',
    marca: obligatorio(v.marca, 'Escribe la marca.', 1, 100),
    modelo: obligatorio(v.modelo, 'Escribe el modelo.', 1, 100),
    serial: sinIdentificador ? 'Escribe el serial o, si el equipo no tiene uno visible, un código interno.' : opcional(v.serial, 100),
    codigoInterno: opcional(v.codigoInterno, 100),
  }
  if (!conFicha) return identificacion
  return {
    ...identificacion,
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
  }
}

const nulo = (valor: string) => valor.trim() || null

export function identificacionDe(v: DatosEquipo): DatosIdentificacion {
  return {
    tipo: v.tipo as TipoEquipo,
    marca: v.marca.trim(),
    modelo: v.modelo.trim(),
    serial: nulo(v.serial),
    codigoInterno: nulo(v.codigoInterno),
  }
}

export function fichaDe(v: DatosEquipo): DatosFicha {
  return {
    procesador: v.procesador.trim(),
    ramGb: Number(v.ramGb),
    almacenamientoTipo: v.almacenamientoTipo as TipoAlmacenamiento,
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
    estadoFisico: (v.estadoFisico as EstadoFisico) || null,
    softwarePrincipal: nulo(v.softwarePrincipal),
    antivirus: nulo(v.antivirus),
    licenciasAlDia: v.licenciasAlDia ? v.licenciasAlDia === 'si' : null,
    ubicacion: nulo(v.ubicacion),
    horarioUso: nulo(v.horarioUso),
  }
}

export interface CampoCambiado {
  clave: string
  nombre: string
  antes: string
  ahora: string
}

/** Los campos que cambian entre dos objetos de la API (con los mismos nombres), escritos para quien lee. */
export function camposCambiados(anterior: object, nuevo: object): CampoCambiado[] {
  const antes = anterior as Record<string, unknown>
  const ahora = nuevo as Record<string, unknown>
  return Object.keys(ahora)
    .filter((clave) => JSON.stringify(antes[clave] ?? null) !== JSON.stringify(ahora[clave] ?? null))
    .map((clave) => ({ clave, nombre: nombreCampo(clave), antes: valorCampo(clave, antes[clave]), ahora: valorCampo(clave, ahora[clave]) }))
}

/** Un objeto de la API escrito para leer: { ramGb: 16 } es { ramGb: { nombre: 'RAM', valor: '16 GB' } }. */
export const vistoDe = (datos: object): Visto =>
  Object.fromEntries(Object.entries(datos).map(([clave, valor]) => [clave, { nombre: nombreCampo(clave), valor: valorCampo(clave, valor) }]))

/** Lo que se ve de un equipo, para decir qué cambió mientras un formulario estaba abierto. */
export function vistoDelEquipo(equipo: Equipo): Visto {
  const servicio = equipo.ultimoServicio
  const { tipo, marca, modelo, serial, codigoInterno } = equipo
  return {
    empresa: { nombre: 'Empresa', valor: equipo.empresaNombre },
    estado: { nombre: 'Estado', valor: NOMBRE_ESTADO[equipo.estado] },
    ...vistoDe({ tipo, marca, modelo, serial, codigoInterno }),
    ...vistoDe(equipo.ficha ?? {}),
    foto: { nombre: 'Foto del equipo', valor: siNo(equipo.tieneFoto) },
    ultimoServicio: {
      nombre: 'Último servicio',
      valor: servicio ? `N.º ${numeroOrden(servicio.numeroOrden)}, en ${NOMBRE_ETAPA[servicio.etapa]}` : 'Ninguno',
    },
  }
}

const enGb = (valor: string) => (/^\d+$/.test(valor.trim()) ? Number(valor) : valor)

/** Los datos de un formulario escritos para leer, con las mismas claves de `vistoDelEquipo`. */
export const vistoDeDatos = (v: DatosEquipo): Visto =>
  vistoDe({
    ...Object.fromEntries((Object.keys(DATOS_VACIOS) as CampoEquipo[]).map((campo) => [campo, v[campo].trim()])),
    ramGb: enGb(v.ramGb),
    almacenamientoGb: enGb(v.almacenamientoGb),
    licenciasAlDia: v.licenciasAlDia ? v.licenciasAlDia === 'si' : null,
  })

/**
 * La vigencia de un formulario sobre un equipo. `inicial` arma sus valores con los datos nuevos: si necesita algo más de la API,
 * lo pide después del equipo, para que la versión nunca sea más nueva que lo que se ve.
 */
export const vigenciaDelEquipo = <V extends object>(
  equipo: Equipo,
  recargar: RecargarEquipo,
  inicial: (equipo: Equipo) => V | Promise<V>,
  { describir, impide }: { describir?: (valores: V) => Visto; impide?: (equipo: Equipo) => string | null } = {},
): Vigencia<V> => ({
  version: equipo.version,
  contexto: vistoDelEquipo(equipo),
  describir,
  recargar: async () => {
    const nuevo = await recargar(impide)
    return 'impedimento' in nuevo ? nuevo : { version: nuevo.version, inicial: await inicial(nuevo), contexto: vistoDelEquipo(nuevo) }
  },
})

/** Qué cambia en la identificación y en la ficha (si `conFicha`) entre los datos vigentes y los del formulario. */
export function cambiosDelEquipo(vigentes: DatosEquipo, nuevos: DatosEquipo, conFicha = true) {
  const identificacion = camposCambiados(identificacionDe(vigentes), identificacionDe(nuevos))
  const ficha = conFicha ? camposCambiados(fichaDe(vigentes), fichaDe(nuevos)) : []
  return { identificacion, ficha, todos: [...identificacion, ...ficha] }
}
