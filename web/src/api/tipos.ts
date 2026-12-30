// Contratos de la API que usa el frontend. Los nombres siguen el JSON de la API (camelCase; enums en snake_case).

export type Rol = 'admin' | 'cliente'

export type TipoEmpresa = 'empresa' | 'persona_natural'

export interface EmpresaDelUsuario {
  id: string
  nombre: string
  tipo: TipoEmpresa
}

/** GET /api/auth/me */
export interface Usuario {
  id: string
  nombre: string
  correo: string
  rol: Rol
  empresas: EmpresaDelUsuario[]
  /** Le falta autorizar el uso de sus datos: hasta entonces la API no le responde nada más. Siempre false para el técnico. */
  autorizacionPendiente: boolean
}

/** Cuerpo de login y de refresh. El refresh token no viene aquí: queda en la cookie HttpOnly vitae_sesion. */
export interface RespuestaTokens {
  tokenAcceso: string
  expiraEn: string
  refreshExpiraEn: string
  tipoToken: string
}

/** Cuerpo de error de la API (RFC 9457). Los errores de validación traen `errors` por campo. */
export interface DetalleProblema {
  title?: string | null
  detail?: string | null
  status?: number | null
  errors?: Record<string, string[]>
  /** Para que la app reconozca el caso, por ejemplo "version_desactualizada". */
  codigo?: string
}

/** Listados por páginas: ?pagina (desde 1) y ?tamano (1 a 100). */
export interface ListaPaginada<T> {
  elementos: T[]
  pagina: number
  tamano: number
  total: number
}

export type EstadoEquipo = 'pendiente' | 'activo' | 'de_baja' | 'rechazado'
export type TipoEquipo = 'escritorio' | 'portatil' | 'todo_en_uno' | 'servidor'
export type TipoAlmacenamiento = 'hdd' | 'ssd' | 'nvme' | 'emmc' | 'otro'
export type EstadoFisico = 'bueno' | 'regular' | 'malo'

export interface FichaTecnica {
  procesador: string
  ramGb: number
  almacenamientoTipo: TipoAlmacenamiento
  almacenamientoGb: number
  sistemaOperativo: string
  versionSo: string
  usoPrincipal: string
  /** Dato personal (Ley 1581): se ve en la app, nunca en los documentos impresos. */
  asignadoA: string
  fechaCompra: string | null
  garantiaHasta: string | null
  placaBase: string | null
  grafica: string | null
  fuente: string | null
  red: string | null
  perifericos: string | null
  estadoFisico: EstadoFisico | null
  softwarePrincipal: string | null
  antivirus: string | null
  licenciasAlDia: boolean | null
  ubicacion: string | null
  horarioUso: string | null
}

/** GET /api/equipos, /api/equipos/{id} y /api/equipos/codigo/{codigo}. */
export interface Equipo {
  id: string
  empresaId: string
  empresaNombre: string
  codigoQr: string
  tipo: TipoEquipo
  marca: string
  modelo: string
  serial: string | null
  codigoInterno: string | null
  estado: EstadoEquipo
  /** null para un cliente si lo registró otra empresa, antes de un traslado. */
  registradoEn: string | null
  /** El último traslado o, si no hubo, el registro. */
  enLaEmpresaDesde: string
  /** null mientras el técnico no confirme un equipo que registró un cliente. */
  ficha: FichaTecnica | null
  tieneFoto: boolean
  /** La foto se borró porque tenía datos personales. Solo se sabe al pedir un equipo, no en la lista. */
  fotoBorrada: boolean
  /** Lo que contó el cliente al registrarlo; null si lo registró el técnico. */
  queLePasa: string | null
  motivoRechazo: string | null
  /** El servicio en curso o, si no hay, el último entregado. null si nunca tuvo uno. */
  ultimoServicio: UltimoServicio | null
  /** Cambia cada vez que cambia el equipo. Se devuelve al editarlo: la API rechaza un cambio hecho sobre datos viejos. */
  version: number
}

export interface UltimoServicio {
  id: string
  numeroOrden: number
  etapa: Etapa
  /** La de la entrega si ya se entregó; si sigue en curso, la del ingreso. */
  fecha: string
}

/** Los equipos por atender: con un servicio abierto, o activos sin servicio en más de seis meses. */
export type Atencion = 'en_curso' | 'sin_servicio'

export type TipoEvento = 'alta' | 'confirmacion' | 'rechazo' | 'baja' | 'servicio' | 'cambio_componente' | 'correccion' | 'traslado'
export type Etapa = 'ingreso' | 'diagnostico' | 'tratamiento' | 'entrega'
export type TipoEvidencia = 'resultado_herramienta' | 'foto' | 'captura'

export interface EtapaServicio {
  etapa: Etapa
  fecha: string
  diagnostico: string | null
  solucionPropuesta: string | null
  loQueSeHizo: string | null
  motivo: string | null
  observacion: string | null
  corregida: boolean
}

export interface Evidencia {
  id: string
  tipo: TipoEvidencia
  descripcion: string | null
  tipoContenido: string
  tamano: number
  fecha: string
  /** Se borró porque tenía datos personales: el archivo es una imagen que lo dice. */
  borrada: boolean
}

export interface Servicio {
  id: string
  numeroOrden: number
  fecha: string
  loQueBuscaCliente: string
  etapaActual: Etapa
  entregado: boolean
  etapas: EtapaServicio[]
  evidencias: Evidencia[]
}

export interface CambioComponente {
  id: string
  /**
   * El equipo en el que se hizo: si movió una pieza, el cambio sale también en la línea de vida del otro. null, igual que el número,
   * si ese otro equipo hoy es de otra empresa.
   */
  equipoCodigo: string | null
  numeroOrden: number | null
  clase: 'hardware' | 'software'
  componente: string
  antes: string | null
  despues: string | null
  /** Campo de la ficha que actualizó, en snake_case ("ram_gb"). */
  campoFicha: string | null
  equipoOrigenCodigo: string | null
  equipoDestinoCodigo: string | null
  corregido: boolean
}

export interface Correccion {
  objetivo: 'evento' | 'equipo'
  eventoCorregidoId: string | null
  motivo: string
  /** Cómo estaba y cómo quedó. Las del equipo traen las secciones "identificacion" y "ficha". */
  versionAnterior: unknown
  versionNueva: unknown
  datosPersonales: { campo: string; valorAnterior: string | null; valorNuevo: string | null }[]
}

/** GET /api/equipos/{id}/historial. La misma respuesta para los dos roles: no trae nada interno. */
export interface EventoHistorial {
  id: string
  tipo: TipoEvento
  fecha: string
  rolAutor: Rol
  motivo: string | null
  /** En el alta de un cliente: lo que contó que le pasa al equipo. */
  queLePasa: string | null
  versionAnterior: unknown
  servicio: Servicio | null
  cambio: CambioComponente | null
  correccion: Correccion | null
  /** En un traslado: cómo llegó el equipo a la empresa. */
  traslado: { diagnostico: string } | null
}

/** Un traslado con lo que solo ve el técnico. */
export interface TrasladoReservado {
  /** El id de su evento en la línea de vida. */
  id: string
  fecha: string
  empresaOrigenId: string
  empresaOrigenNombre: string
  empresaDestinoNombre: string
  motivo: string
}

/** Un componente que se cambió, sin ningún texto escrito por alguien. */
export interface ComponenteCambiado {
  clase: 'hardware' | 'software'
  /** El campo de la ficha que actualizó, en snake_case ("ram_gb"). */
  campoFicha: string | null
  fecha: string
}

/** GET /api/empresas (solo admin). */
export interface Empresa {
  id: string
  nombre: string
  tipo: TipoEmpresa
  /** Correo o teléfono de contacto. */
  contacto: string
  activa: boolean
  version: number
}

/** Una versión de la parte interna de un evento. Solo admin: el cliente nunca la pide ni la ve. */
export interface ParteInterna {
  id: string
  eventoId: string
  version: number
  notas: string | null
  precio: number | null
  minutosInvertidos: number | null
  motivoCambio: string | null
  fecha: string
}

/** Campos de la ficha que un cambio de componente puede actualizar (snake_case, como los envía la API). */
export type CampoFicha =
  | 'procesador'
  | 'ram_gb'
  | 'almacenamiento_tipo'
  | 'almacenamiento_gb'
  | 'sistema_operativo'
  | 'version_so'
  | 'placa_base'
  | 'grafica'
  | 'fuente'
  | 'red'
  | 'perifericos'
  | 'software_principal'
  | 'antivirus'

/** GET /api/usuarios (solo admin). */
export interface UsuarioAdministrado {
  id: string
  nombre: string
  correo: string
  rol: Rol
  activo: boolean
  datosBorradosEn: string | null
  empresaIds: string[]
  /** false: todavía no definió su contraseña (le falta el enlace de invitación). */
  tieneContrasena: boolean
  /** De la más reciente a la más antigua. */
  autorizaciones: Autorizacion[]
  version: number
}

/** Constancia de una autorización del uso de datos personales. */
export interface Autorizacion {
  versionAviso: number
  fecha: string
  medio: 'invitacion' | 'al_entrar' | 'declarada_por_tecnico'
}

/** GET /api/privacidad: el aviso corto y la política, con el formato de TextoLegal. */
export interface Privacidad {
  version: number
  publicadoEn: string
  aviso: string
  politica: string
  responsable: string
  correo: string
  /** null si el técnico no lo publica. */
  telefono: string | null
}

/** POST /api/invitaciones/consulta */
export interface InvitacionConsultada {
  pideAutorizacion: boolean
}

/** POST /api/usuarios/{id}/invitacion: el enlace de un solo uso. Se muestra una vez y nunca se guarda. */
export interface Invitacion {
  enlace: string
  expiraEn: string
}

/** GET /api/supresiones: una solicitud de borrado de datos personales. */
export interface SolicitudDeBorrado {
  id: string
  usuarioId: string | null
  usuarioNombre: string | null
  cuentaBorrada: boolean
  /** Días sin hora: "2026-12-28". */
  solicitadaEn: string
  limite: string
  /** Cómo llegó. Es una lista: aquí no se puede escribir un dato de la persona. */
  medio: 'correo' | 'telefono' | 'en_persona' | 'otro_medio'
  atendidaEn: string | null
  borrados: number
}

/** Qué se borró: dónde, cuándo y quién, nunca qué. */
export interface Constancia {
  fecha: string
  autorNombre: string
  lugar: string
  registroId: string
}

export interface SolicitudConConstancia {
  solicitud: SolicitudDeBorrado
  constancia: Constancia[]
}

/** Un texto que contiene el dato buscado, y cómo quedaría. */
export interface Coincidencia {
  tabla: string
  registroId: string
  campo: string
  lugar: string
  antes: string
  despues: string
  equipoCodigo: string | null
  equipo: string | null
  tipoEvento: string | null
  fecha: string | null
  empresa: string | null
}

export interface CuentaCoincidente {
  id: string
  nombre: string
  correo: string
}

export interface ResultadoBusqueda {
  coincidencias: Coincidencia[]
  hayMas: boolean
  cuentas: CuentaCoincidente[]
}

export interface ArchivoDeEquipo {
  id: string
  tipoContenido: string
  tamano: number
  creadoEn: string
  empresa: string
  numeroOrden: number | null
  descripcion: string | null
  esFotoActual: boolean
  borrado: boolean
}
