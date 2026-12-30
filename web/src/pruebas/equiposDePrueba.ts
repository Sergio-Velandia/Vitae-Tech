// Equipos e historial ficticios, con la forma exacta del JSON de la API.
import type { Equipo, EventoHistorial, ListaPaginada } from '../api/tipos.ts'

export const ID_EQUIPO = '0b8a1f7e-0000-4000-8000-0000000000a1'
export const ID_EVIDENCIA_IMAGEN = '0b8a1f7e-0000-4000-8000-0000000000d1'
export const ID_EVIDENCIA_PDF = '0b8a1f7e-0000-4000-8000-0000000000d2'

export const equipoDePrueba: Equipo = {
  id: ID_EQUIPO,
  empresaId: '0b8a1f7e-0000-4000-8000-0000000000e1',
  empresaNombre: 'Papelería de Prueba',
  codigoQr: 'VT-PRUE0001',
  tipo: 'portatil',
  marca: 'Marca Ficticia',
  modelo: 'Modelo X1',
  serial: 'SN-PRUE-0001',
  codigoInterno: null,
  estado: 'activo',
  registradoEn: '2026-11-20T18:38:00+00:00',
  enLaEmpresaDesde: '2026-11-20T18:38:00+00:00',
  ficha: {
    procesador: 'Procesador de prueba',
    ramGb: 16,
    almacenamientoTipo: 'nvme',
    almacenamientoGb: 512,
    sistemaOperativo: 'Sistema de prueba',
    versionSo: '24H2',
    usoPrincipal: 'Contabilidad',
    asignadoA: 'Área de contabilidad',
    fechaCompra: '2025-03-15',
    garantiaHasta: null,
    placaBase: null,
    grafica: null,
    fuente: null,
    red: null,
    perifericos: null,
    estadoFisico: 'bueno',
    softwarePrincipal: null,
    antivirus: null,
    licenciasAlDia: true,
    ubicacion: 'Oficina principal',
    horarioUso: null,
  },
  tieneFoto: true,
  fotoBorrada: false,
  queLePasa: null,
  motivoRechazo: null,
  ultimoServicio: { id: 'e5', numeroOrden: 2, etapa: 'diagnostico', fecha: '2026-12-18T18:38:00+00:00' },
  version: 7,
}

const base = { rolAutor: 'admin' as const, motivo: null, queLePasa: null, versionAnterior: null, servicio: null, cambio: null, correccion: null, traslado: null }
const etapaVacia = { diagnostico: null, solucionPropuesta: null, loQueSeHizo: null, motivo: null, observacion: null, corregida: false }

const cronologico: EventoHistorial[] = [
  { ...base, id: 'e1', tipo: 'alta', fecha: '2026-11-20T18:38:00+00:00' },
  {
    ...base,
    id: 'e2',
    tipo: 'servicio',
    fecha: '2026-11-30T18:38:00+00:00',
    servicio: {
      id: 'e2',
      numeroOrden: 1,
      fecha: '2026-11-30T18:38:00+00:00',
      loQueBuscaCliente: 'El portátil se pone lento al abrir el programa contable.',
      etapaActual: 'entrega',
      entregado: true,
      etapas: [
        { ...etapaVacia, etapa: 'ingreso', fecha: '2026-11-30T18:38:00+00:00' },
        { ...etapaVacia, etapa: 'diagnostico', fecha: '2026-11-30T21:38:00+00:00', diagnostico: 'Le falta memoria RAM.', solucionPropuesta: 'Ampliar la RAM.', corregida: true },
        { ...etapaVacia, etapa: 'tratamiento', fecha: '2026-12-01T18:38:00+00:00', loQueSeHizo: 'Se instaló un módulo de RAM.', motivo: 'Con más RAM deja de congelarse.' },
        { ...etapaVacia, etapa: 'entrega', fecha: '2026-12-02T18:38:00+00:00', observacion: 'Se entrega funcionando.' },
      ],
      evidencias: [
        { id: ID_EVIDENCIA_IMAGEN, tipo: 'foto', descripcion: 'Módulo instalado', tipoContenido: 'image/jpeg', tamano: 204_800, fecha: '2026-12-01T19:00:00+00:00', borrada: false },
        { id: ID_EVIDENCIA_PDF, tipo: 'resultado_herramienta', descripcion: 'Prueba de memoria', tipoContenido: 'application/pdf', tamano: 3_145_728, fecha: '2026-12-01T19:05:00+00:00', borrada: false },
      ],
    },
  },
  {
    ...base,
    id: 'e3',
    tipo: 'cambio_componente',
    fecha: '2026-12-01T18:38:00+00:00',
    cambio: {
      id: 'e3', equipoCodigo: 'VT-PRUE0001', numeroOrden: 1, clase: 'hardware', componente: 'Memoria RAM', antes: '8 GB', despues: '16 GB', campoFicha: 'ram_gb',
      equipoOrigenCodigo: null, equipoDestinoCodigo: null, corregido: false,
    },
  },
  {
    ...base,
    id: 'e4',
    tipo: 'correccion',
    fecha: '2026-12-03T18:38:00+00:00',
    correccion: {
      objetivo: 'evento',
      eventoCorregidoId: 'e2',
      motivo: 'El diagnóstico tenía un error de digitación.',
      versionAnterior: { etapa: 'diagnostico', diagnostico: 'Le falta disco.', solucionPropuesta: 'Ampliar la RAM.' },
      versionNueva: { etapa: 'diagnostico', diagnostico: 'Le falta memoria RAM.', solucionPropuesta: 'Ampliar la RAM.' },
      datosPersonales: [],
    },
  },
  {
    ...base,
    id: 'e5',
    tipo: 'servicio',
    fecha: '2026-12-18T18:38:00+00:00',
    servicio: {
      id: 'e5',
      numeroOrden: 2,
      fecha: '2026-12-18T18:38:00+00:00',
      loQueBuscaCliente: 'La batería dura menos de una hora.',
      etapaActual: 'diagnostico',
      entregado: false,
      etapas: [
        { ...etapaVacia, etapa: 'ingreso', fecha: '2026-12-18T18:38:00+00:00' },
        { ...etapaVacia, etapa: 'diagnostico', fecha: '2026-12-19T18:38:00+00:00', diagnostico: 'La batería conserva el 41 % de su capacidad.', solucionPropuesta: 'Reemplazar la batería.' },
      ],
      evidencias: [],
    },
  },
]

/** Como lo pide la app: lo más reciente primero. */
export const historialDePrueba = cronologico.toReversed()

export function pagina<T>(elementos: T[], total = elementos.length, numero = 1, tamano = 100): ListaPaginada<T> {
  return { elementos, pagina: numero, tamano, total }
}
