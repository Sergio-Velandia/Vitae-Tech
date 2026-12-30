// Lo común de los formularios con sesión: validación al salir de cada campo y al enviar, foco en el primer error,
// errores de la API ligados a su campo, fallas del sistema aparte, borrador en la pestaña y datos que cambiaron entre tanto.
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { ErrorApi, ErrorSinConexion, SesionTerminada } from '../api/errores.ts'
import { useUsuario } from '../sesion/contexto.ts'
import { useBorrador } from './borrador.ts'
import { ponerAlDia, textoEscrito, type Conflicto, type Vigencia } from './vigencia.ts'

/** Errores por campo. Las claves de listas van con punto: "cambios.0.componente". */
export type Errores = Record<string, string | undefined>

export type FalloDelSistema = 'sin-conexion' | 'sistema' | null

interface Opciones<V extends object> {
  /** Clave del borrador en la pestaña; null si el formulario no guarda borrador. */
  borrador: string | null
  inicial: V
  validar: (valores: V) => Errores
  /**
   * Secciones del cuerpo que la API antepone a los campos ("Ficha.RamGb", "Diagnostico.Diagnostico"): se quitan para
   * encontrar el campo del formulario.
   */
  secciones?: readonly string[]
  /** Claves de la API que van a otro campo, antes de quitar las secciones: { Motivo: 'motivoCorreccion' }. */
  alias?: Readonly<Record<string, string>>
  /** Se llama con los campos que tienen error, antes de enfocar el primero (por ejemplo, para mostrar su paso). */
  alHallarErrores?: (campos: string[]) => void
  /** Si edita algo que otra persona puede cambiar: su versión y cómo volver a pedirlo. */
  vigencia?: Vigencia<V>
}

/** Id del control de un campo: "cambios.0.componente" es "cambios-0-componente". */
export const idDeCampo = (clave: string) => clave.replaceAll('.', '-')

const camel = (texto: string) => texto.charAt(0).toLowerCase() + texto.slice(1)

/** "Tratamiento.Cambios[0].Componente" → "cambios.0.componente", si la primera parte es una sección. */
export function claveDeApi(clave: string, secciones: readonly string[]): string {
  const partes = clave.replace(/\[(\d+)\]/g, '.$1').split('.').filter(Boolean).map(camel)
  // Las secciones pueden venir anidadas: "Equipo.Ficha.RamGb".
  while (partes.length > 1 && secciones.some((s) => s.toLowerCase() === partes[0]?.toLowerCase())) partes.shift()
  return partes.join('.')
}

export function useFormulario<V extends object>(opciones: Opciones<V>) {
  const { borrador, inicial, validar, secciones = [], alias = {}, alHallarErrores, vigencia } = opciones
  const usuario = useUsuario()
  const { valores, setValores, partida, partirDe, recuperado, descartar, terminar } = useBorrador(
    usuario.id,
    borrador,
    { version: vigencia?.version ?? 0, inicial, contexto: vigencia?.contexto },
    vigencia !== undefined,
  )
  const [tocados, setTocados] = useState<ReadonlySet<string>>(new Set())
  const [errores, setErrores] = useState<Errores>({})
  const [enviando, setEnviando] = useState(false)
  const [mensaje, setMensaje] = useState<string | null>(null)
  const [fallo, setFallo] = useState<FalloDelSistema>(null)
  const [conflicto, setConflicto] = useState<Conflicto | null>(null)
  // Mientras se vuelven a pedir los datos, la persona puede seguir escribiendo.
  const enPantalla = useRef(valores)
  useEffect(() => {
    enPantalla.current = valores
  }, [valores])

  const campos = Object.keys(inicial)

  /** El campo de un error de la API, con las mayúsculas del formulario; null si no es de ningún campo. */
  function campoDe(clave: string): string | null {
    const normal = alias[clave] ?? claveDeApi(clave, secciones)
    const [primero, ...resto] = normal.split('.')
    const delFormulario = campos.find((c) => c.toLowerCase() === primero?.toLowerCase())
    return delFormulario ? [delFormulario, ...resto].join('.') : null
  }

  function enfocar(encontrados: Errores) {
    const claves = Object.entries(encontrados).flatMap(([clave, error]) => (error ? [clave] : []))
    if (claves.length === 0) return
    alHallarErrores?.(claves)
    // Después de que React pinte (el campo puede estar en otro paso), el primero en el orden de la página.
    setTimeout(() => {
      const ids = new Set(claves.map(idDeCampo))
      const primero = [...document.querySelectorAll<HTMLElement>('[id]')].find((el) => ids.has(el.id))
      primero?.focus()
    }, 0)
  }

  function cambiar<K extends keyof V & string>(nombre: K, valor: V[K]) {
    const nuevos = { ...valores, [nombre]: valor }
    setValores(nuevos)
    // Mientras escribe, solo se corrige un error que ya estaba a la vista.
    if (tocados.has(nombre) || errores[nombre]) setErrores((e) => ({ ...e, [nombre]: validar(nuevos)[nombre] }))
  }

  function salir(nombre: keyof V & string) {
    setTocados((t) => new Set(t).add(nombre))
    setErrores((e) => ({ ...e, [nombre]: validar(valores)[nombre] }))
  }

  /**
   * Valida (solo `soloCampos`, si se dan) y, si todo está bien, ejecuta la acción. Devuelve true si la acción terminó
   * bien: el borrador ya se borró y el formulario puede navegar. La acción recibe la versión de los datos con los que empezó
   * lo escrito, no la de los que estén en pantalla.
   */
  async function enviar(accion: ((valores: V, version: number) => Promise<void>) | null, soloCampos?: readonly string[]): Promise<boolean> {
    if (enviando) return false
    const todos = validar(valores)
    const encontrados = soloCampos
      ? Object.fromEntries(Object.entries(todos).filter(([clave]) => soloCampos.includes(clave.split('.')[0] ?? '')))
      : todos
    setTocados((t) => new Set([...t, ...(soloCampos ?? campos)]))
    // Con soloCampos (un paso de un formulario largo) se conservan los errores de los demás pasos.
    setErrores((e) => (soloCampos ? { ...e, ...Object.fromEntries(soloCampos.map((c) => [c, undefined])), ...encontrados } : encontrados))
    setMensaje(null)
    setFallo(null)
    if (Object.values(encontrados).some(Boolean)) {
      enfocar(encontrados)
      return false
    }
    if (!accion) return true

    setEnviando(true)
    try {
      await accion(valores, partida.version)
      terminar()
      return true
    } catch (error) {
      if (error instanceof SesionTerminada) return false
      if (vigencia && error instanceof ErrorApi && error.status === 409 && (await actualizar(vigencia))) return false
      if (error instanceof ErrorApi) {
        const deCampos: Errores = {}
        const sueltos: string[] = []
        for (const [clave, mensajes] of Object.entries(error.errores)) {
          const delFormulario = campoDe(clave)
          if (delFormulario && mensajes[0]) deCampos[delFormulario] = mensajes[0]
          else sueltos.push(...mensajes)
        }
        setErrores(deCampos)
        if (sueltos.length > 0) setMensaje(sueltos.join(' '))
        else if (Object.keys(deCampos).length === 0) setMensaje(error.detalle ?? error.titulo)
        enfocar(deCampos)
      } else {
        setFallo(error instanceof ErrorSinConexion ? 'sin-conexion' : 'sistema')
      }
      return false
    } finally {
      setEnviando(false)
    }
  }

  /**
   * La API rechazó el guardado con un 409: se vuelven a pedir los datos. Devuelve true si cambiaron o si la acción ya no se
   * puede hacer; false si el 409 fue por otra cosa (un correo repetido) o si no se pudo preguntar.
   */
  async function actualizar({ recargar, describir }: Vigencia<V>): Promise<boolean> {
    try {
      const actual = await recargar()
      if ('impedimento' in actual) {
        setConflicto(actual)
        return true
      }
      if (actual.version === partida.version) return false
      const alDia = ponerAlDia(partida, enPantalla.current, actual, describir)
      partirDe(actual, alDia.valores)
      setErrores({})
      setConflicto({ campos: alDia.campos })
      return true
    } catch (error) {
      return error instanceof SesionTerminada
    }
  }

  /** Lo que necesita un control de texto para un campo. */
  function campo<K extends keyof V & string>(nombre: K): PropsDeCampo {
    return {
      id: idDeCampo(nombre),
      valor: valores[nombre] as string,
      alCambiar: (valor: string) => cambiar(nombre, valor as V[K]),
      alSalir: () => salir(nombre),
      error: errores[nombre],
    }
  }

  return {
    valores,
    setValores,
    cambiar,
    campo,
    errores,
    setErrores,
    enviar,
    enviando,
    mensaje,
    fallo,
    cerrarFallo: () => setFallo(null),
    /** Los datos con los que empezó lo escrito: contra ellos se dice qué cambia. */
    partida: partida.inicial,
    conflicto,
    /** Lo que la persona ha escrito, para copiarlo si ya no se puede guardar. */
    escrito: () => textoEscrito(valores, partida.inicial),
    borradorRecuperado: recuperado,
    descartarBorrador: () => {
      descartar()
      setErrores({})
      setTocados(new Set())
      setConflicto(null)
    },
  }
}

/** Lo que `campo(nombre)` le da a un control de texto. */
export interface PropsDeCampo {
  id: string
  valor: string
  alCambiar: (valor: string) => void
  alSalir: () => void
  error: string | undefined
}

/** Para los onSubmit: evita el envío del navegador y descarta la promesa. */
export const alEnviar = (accion: () => Promise<unknown>) => (evento: FormEvent) => {
  evento.preventDefault()
  void accion()
}
