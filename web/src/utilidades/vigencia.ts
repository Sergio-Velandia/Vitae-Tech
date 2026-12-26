// Editar algo que otra persona (o la misma, en otro dispositivo) pudo cambiar. El formulario recuerda la versión de los datos
// con los que empezó y la API rechaza el guardado si ya no es la vigente. Entonces se vuelven a pedir los datos: lo que la
// persona no tocó toma el valor nuevo, lo que escribió se queda, y ve qué cambió antes de volver a guardar.

/** Datos escritos para leer, por clave: { ramGb: { nombre: 'RAM', valor: '16 GB' } }. */
export type Visto = Readonly<Record<string, { nombre: string; valor: string }>>

/** Los datos de los que parte un formulario. */
export interface Partida<V> {
  version: number
  inicial: V
  /** Lo que la persona ve y no está en el formulario (por ejemplo, el estado del equipo): también se avisa si cambia. */
  contexto?: Visto
}

/** La acción ya no se puede hacer, y por qué. */
export interface Impedimento {
  impedimento: string
}

export interface Vigencia<V> {
  version: number
  contexto?: Visto
  /** Los campos del formulario escritos para leer, con las mismas claves. */
  describir?: (valores: V) => Visto
  /** Vuelve a pedir los datos a la API. */
  recargar: () => Promise<Partida<V> | Impedimento>
}

export interface CampoQueCambio {
  clave: string
  nombre: string
  alAbrir: string
  ahora: string
  /** Lo que la persona escribió en ese campo; undefined si no lo tocó. */
  escrito?: string
  delFormulario: boolean
}

export type Conflicto = { campos: CampoQueCambio[] } | Impedimento

const VACIO = '(vacío)'
const distintos = (a: unknown, b: unknown) => JSON.stringify(a) !== JSON.stringify(b)
const claves = <V extends object>(valores: V) => Object.keys(valores) as (keyof V & string)[]

/** Los valores del formulario sobre los datos nuevos, y qué cambió entre los datos de partida y los nuevos. */
export function ponerAlDia<V extends object>(partida: Partida<V>, valores: V, actual: Partida<V>, describir: (v: V) => Visto = () => ({})) {
  const tocados = new Set<string>(claves(valores).filter((c) => distintos(valores[c], partida.inicial[c])))
  const nuevos = { ...valores }
  for (const clave of claves(valores)) if (!tocados.has(clave)) nuevos[clave] = actual.inicial[clave]

  const antes = { ...partida.contexto, ...describir(partida.inicial) }
  const ahora = { ...actual.contexto, ...describir(actual.inicial) }
  const escritos = describir(valores)
  const campos = [...new Set([...Object.keys(antes), ...Object.keys(ahora)])]
    .filter((clave) => (antes[clave]?.valor ?? VACIO) !== (ahora[clave]?.valor ?? VACIO))
    .map((clave): CampoQueCambio => ({
      clave,
      nombre: (ahora[clave] ?? antes[clave])!.nombre,
      alAbrir: antes[clave]?.valor ?? VACIO,
      ahora: ahora[clave]?.valor ?? VACIO,
      escrito: tocados.has(clave) ? escritos[clave]?.valor : undefined,
      delFormulario: clave in escritos,
    }))
  return { valores: nuevos, campos }
}

/** Ids y nombres de campos ("ram_gb"): no son texto que alguien haya escrito. */
const NO_ES_TEXTO = /^(?:[0-9a-f-]{36}|[a-z]+(?:_[a-z]+)+)$/

/** Lo que la persona escribió, para copiarlo cuando ya no se puede guardar. */
export function textoEscrito(valores: object, inicial: object): string {
  const textos: string[] = []
  const reunir = (valor: unknown, original: unknown) => {
    if (typeof valor === 'string') {
      if (valor.trim() && valor !== original && !NO_ES_TEXTO.test(valor.trim())) textos.push(valor.trim())
    } else if (typeof valor === 'object' && valor !== null) {
      for (const [clave, hijo] of Object.entries(valor)) reunir(hijo, (original as Record<string, unknown> | undefined)?.[clave])
    }
  }
  reunir(valores, inicial)
  return textos.join('\n\n')
}
