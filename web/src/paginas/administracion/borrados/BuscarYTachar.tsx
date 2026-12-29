// Busca un dato en todos los textos, muestra cómo quedaría cada uno y tacha solo los que se elijan.
import { CircleAlert } from 'lucide-react'
import { useId, useState, type FormEvent } from 'react'
import { buscarDato, tacharDato } from '../../../api/supresiones.ts'
import type { Coincidencia, CuentaCoincidente, ResultadoBusqueda } from '../../../api/tipos.ts'
import { Aviso } from '../../../componentes/Aviso.tsx'
import { Boton } from '../../../componentes/Boton.tsx'
import { Campo } from '../../../componentes/Campo.tsx'
import { TextoComparado } from '../../../componentes/TextoComparado.tsx'
import { fecha, nombreCampo } from '../../../utilidades/formato.ts'
import { mensajeDeFallo } from '../usuarios/comun.ts'
import { cuantos, errorDe, esParteDe } from './comun.ts'
import { ConfirmarBorrado } from './ConfirmarBorrado.tsx'

interface Props {
  solicitudId: string
  alBorrar: (hecho: string) => Promise<void>
  /** Después de cada búsqueda: en cuántos textos sigue ese dato. */
  alHallar: (dato: string, quedan: number) => void
  /** La cuenta de la persona, si se sabe cuál es: su nombre completo y su correo se sugieren para buscar. */
  cuenta: CuentaCoincidente | null
  /** null si la solicitud ya tiene una cuenta. */
  alElegirCuenta: ((cuenta: CuentaCoincidente) => void) | null
}

const claveDe = (c: Coincidencia) => `${c.tabla} ${c.campo} ${c.registroId}`

export function BuscarYTachar({ solicitudId, alBorrar, alHallar, cuenta, alElegirCuenta }: Props) {
  const [texto, setTexto] = useState('')
  const [error, setError] = useState<string | undefined>()
  const [fallo, setFallo] = useState<string | null>(null)
  const [ocupado, setOcupado] = useState(false)
  // El dato con el que se buscó: es el que se tacha, aunque después se cambie el campo.
  const [hallado, setHallado] = useState<{ dato: string; resultado: ResultadoBusqueda } | null>(null)
  const [elegidas, setElegidas] = useState<ReadonlySet<string>>(new Set())

  async function buscar(dato: string) {
    setHallado(null)
    setElegidas(new Set())
    const resultado = await buscarDato(solicitudId, dato)
    setHallado({ dato, resultado })
    alHallar(dato, resultado.coincidencias.length)
  }

  function alEnviar(evento: FormEvent) {
    evento.preventDefault()
    void buscarLo(texto.trim())
  }

  async function buscarLo(dato: string) {
    if (ocupado) return
    setTexto(dato)
    setFallo(null)
    setError(dato.length < 3 ? 'Escribe al menos 3 caracteres.' : undefined)
    if (dato.length < 3) return document.getElementById('dato')?.focus()
    setOcupado(true)
    try {
      await buscar(dato)
    } catch (falla) {
      const deCampo = errorDe(falla, 'Fragmento')
      if (deCampo) setError(deCampo)
      else setFallo(mensajeDeFallo(falla, 'buscó'))
    }
    setOcupado(false)
  }

  // Del que se está buscando se sabe más que del campo: puede haberlo encontrado la propia búsqueda.
  const parcial = hallado && [cuenta, ...hallado.resultado.cuentas].find((c) => c && esParteDe(hallado.dato, c.nombre))

  return (
    <>
      {cuenta && <Sugerencias cuenta={cuenta} alBuscar={(dato) => void buscarLo(dato)} />}
      <form noValidate onSubmit={alEnviar} className="space-y-3">
        <Campo
          id="dato"
          etiqueta="Dato que se va a borrar"
          pista="Su nombre, su correo, su teléfono o su usuario de Windows, uno a la vez. Empieza por el nombre completo y sigue con cada parte sola: no reconoce apodos ni errores de escritura."
          valor={texto}
          alCambiar={setTexto}
          error={error}
          maxLength={200}
          autoComplete="off"
          spellCheck={false}
        />
        <Aviso>{fallo}</Aviso>
        <Boton type="submit" ocupado={ocupado} textoOcupado="Buscando…">
          Buscar
        </Boton>
      </form>
      <div aria-live="polite" className="mt-5 empty:hidden">
        {hallado && <Resumen resultado={hallado.resultado} />}
        {hallado && parcial && hallado.resultado.coincidencias.length > 0 && (
          <div className="mt-3 flex gap-2.5 rounded-md border border-texto p-3">
            <CircleAlert aria-hidden className="mt-0.5 size-5 shrink-0" />
            <div>
              <p>
                «{hallado.dato}» es solo una parte de «{parcial.nombre}». Si borras eso, el resto del nombre se queda en el texto. Borra primero el
                nombre completo.
              </p>
              <Boton variante="secundario" className="mt-3" onClick={() => void buscarLo(parcial.nombre)}>
                Buscar el nombre completo
              </Boton>
            </div>
          </div>
        )}
      </div>
      {hallado && alElegirCuenta && <Cuentas cuentas={hallado.resultado.cuentas} alElegir={alElegirCuenta} />}
      {hallado && hallado.resultado.coincidencias.length > 0 && (
        <>
          <ElegirTodas coincidencias={hallado.resultado.coincidencias} elegidas={elegidas} alCambiar={setElegidas} />
          <ul className="mt-3 grid gap-3">
            {hallado.resultado.coincidencias.map((c) => (
              <li key={claveDe(c)}>
                <Coincidente
                  coincidencia={c}
                  elegida={elegidas.has(claveDe(c))}
                  alCambiar={(si) =>
                    setElegidas((antes) => {
                      const nuevas = new Set(antes)
                      if (si) nuevas.add(claveDe(c))
                      else nuevas.delete(claveDe(c))
                      return nuevas
                    })
                  }
                />
              </li>
            ))}
          </ul>
          {elegidas.size === 0 ? (
            <p className="mt-4 text-secundario">Marca los textos que hablan de esta persona.</p>
          ) : (
            <>
              <SinMarcar cuantas={hallado.resultado.coincidencias.length - elegidas.size} />
              <ConfirmarBorrado
              id="confirmar-textos"
              boton={`Borrar el dato en ${cuantos(elegidas.size, 'texto', 'textos')}`}
              accion="borró el dato"
              alConfirmar={async () => {
                await tacharDato(solicitudId, hallado.dato, hallado.resultado.coincidencias.filter((c) => elegidas.has(claveDe(c))))
                await alBorrar(`Borraste el dato en ${cuantos(elegidas.size, 'texto', 'textos')}.`)
                await buscar(hallado.dato)
              }}
            >
              Revisé cómo queda cada texto y entiendo que no se puede deshacer.
            </ConfirmarBorrado>
            </>
          )}
        </>
      )}
    </>
  )
}

/** Lo que ya se sabe de la persona, para no escribirlo a mano ni a medias. */
function Sugerencias({ cuenta, alBuscar }: { cuenta: CuentaCoincidente; alBuscar: (dato: string) => void }) {
  return (
    <section aria-label="Datos de su cuenta" className="mb-5">
      <p>Busca primero estos dos, completos:</p>
      <ul className="mt-2 flex flex-wrap gap-2">
        {[cuenta.nombre, cuenta.correo].map((dato) => (
          <li key={dato} className="max-w-full">
            <Boton variante="secundario" className="max-w-full" onClick={() => alBuscar(dato)}>
              <span className="min-w-0 break-words">Buscar «{dato}»</span>
            </Boton>
          </li>
        ))}
      </ul>
    </section>
  )
}

/** Un texto sin marcar puede ser de otra persona con el mismo nombre, o un olvido: se avisa antes de borrar. */
function SinMarcar({ cuantas }: { cuantas: number }) {
  if (cuantas === 0) return null
  return (
    <p className="mt-4 flex gap-2.5">
      <CircleAlert aria-hidden className="mt-0.5 size-5 shrink-0" />
      {cuantas === 1 ? 'Queda 1 texto sin marcar: ahí el dato no se borra.' : `Quedan ${cuantas} textos sin marcar: ahí el dato no se borra.`}
    </p>
  )
}

function Resumen({ resultado: { coincidencias, hayMas } }: { resultado: ResultadoBusqueda }) {
  if (coincidencias.length === 0) {
    return <p>Ese dato no está en ningún texto. Las fotos y los archivos se revisan aparte, aquí abajo.</p>
  }
  return (
    <p>
      {hayMas
        ? `Se muestran los primeros ${coincidencias.length} textos. Borra estos y vuelve a buscar.`
        : `Está en ${cuantos(coincidencias.length, 'texto', 'textos')}.`}
    </p>
  )
}

function Cuentas({ cuentas, alElegir }: { cuentas: CuentaCoincidente[]; alElegir: (cuenta: CuentaCoincidente) => void }) {
  if (cuentas.length === 0) return null
  return (
    <ul className="mt-3 grid gap-3">
      {cuentas.map((cuenta) => (
        <li key={cuenta.id} className="rounded-md border border-borde/50 p-4">
          <p>
            También hay una cuenta: <span className="font-semibold">{cuenta.nombre}</span>, <span className="break-all">{cuenta.correo}</span>
          </p>
          <Boton variante="secundario" className="mt-3" onClick={() => alElegir(cuenta)}>
            Es la cuenta de esta persona
          </Boton>
        </li>
      ))}
    </ul>
  )
}

interface PropsElegirTodas {
  coincidencias: Coincidencia[]
  elegidas: ReadonlySet<string>
  alCambiar: (elegidas: ReadonlySet<string>) => void
}

function ElegirTodas({ coincidencias, elegidas, alCambiar }: PropsElegirTodas) {
  if (coincidencias.length < 2) return null
  const todas = elegidas.size === coincidencias.length
  return (
    <Boton variante="secundario" className="mt-3" onClick={() => alCambiar(new Set(todas ? [] : coincidencias.map(claveDe)))}>
      {todas ? 'Quitar todas las marcas' : 'Marcar todos'}
    </Boton>
  )
}

const NOMBRE_EVENTO: Record<string, string> = {
  alta: 'Alta',
  confirmacion: 'Confirmación',
  rechazo: 'Rechazo',
  baja: 'Baja',
  traslado: 'Traslado',
  servicio: 'Servicio',
  cambio_componente: 'Cambio de componente',
  correccion: 'Corrección',
}

/** Las copias guardadas llegan como "asignadoA: valor": se muestran con el nombre del campo. */
const conNombres = (texto: string) => texto.replace(/^([a-zA-Z]+): /gm, (_, campo: string) => `${nombreCampo(campo)}: `)

const GUARDADAS = new Set(['version_anterior', 'version_nueva', 'datos_anteriores'])

function Coincidente({ coincidencia: c, elegida, alCambiar }: { coincidencia: Coincidencia; elegida: boolean; alCambiar: (si: boolean) => void }) {
  const mostrar = GUARDADAS.has(c.campo) ? conNombres : (texto: string) => texto
  const equipo = c.equipoCodigo && `${c.equipoCodigo}, ${c.equipo}`
  const deEvento = c.tipoEvento && c.fecha && `${NOMBRE_EVENTO[c.tipoEvento] ?? 'Evento'} del ${fecha(c.fecha)}`
  const id = useId()
  return (
    <div className="rounded-md border border-borde/50 pb-4 has-checked:border-acento">
      <label className="flex min-h-12 cursor-pointer items-center gap-3 px-4 font-semibold">
        <input
          type="checkbox"
          checked={elegida}
          onChange={(evento) => alCambiar(evento.target.checked)}
          aria-describedby={id}
          className="size-5 shrink-0 accent-acento"
        />
        {c.lugar}
      </label>
      <p id={id} className="px-4 text-sm text-secundario empty:hidden sm:pl-12">
        {[equipo, deEvento, c.empresa].filter(Boolean).join('. ')}
      </p>
      <dl className="mt-2 px-4 sm:pl-12">
        <dt className="sr-only">Cómo queda</dt>
        <TextoComparado antes={mostrar(c.antes)} ahora={mostrar(c.despues)} nombreAhora="Queda" />
      </dl>
    </div>
  )
}
