// Controles de formulario de la base, con el mismo trato de errores que Campo: icono, texto y borde, ligados al
// control con aria-describedby y anunciados al aparecer.
import { useId, type ReactNode, type Ref, type SelectHTMLAttributes, type TextareaHTMLAttributes } from 'react'
import { CLASES_INPUT, Etiqueta, MensajeDeCampo } from './Campo.tsx'

const CLASES_ERROR = 'border-texto ring-1 ring-texto ring-inset'

interface Comunes {
  id: string
  etiqueta: string
  error?: string | undefined
  pista?: string | undefined
  opcional?: boolean | undefined
}

function describe(id: string, pista: string | undefined) {
  return [pista ? `${id}-pista` : null, `${id}-error`].filter(Boolean).join(' ')
}

function Pista({ id, children }: { id: string; children: string | undefined }) {
  if (!children) return null
  return (
    <p id={`${id}-pista`} className="text-sm text-secundario">
      {children}
    </p>
  )
}

type AtributosArea = Omit<TextareaHTMLAttributes<HTMLTextAreaElement>, 'id' | 'value' | 'onChange' | 'onBlur'>

/** Texto largo: diagnósticos, motivos, observaciones. */
export function AreaTexto(
  props: Comunes & AtributosArea & { valor: string; alCambiar: (valor: string) => void; alSalir?: () => void },
) {
  const { id, etiqueta, error, pista, opcional, valor, alCambiar, alSalir, rows = 4, ...resto } = props
  return (
    <div>
      <Etiqueta para={id} opcional={opcional}>
        {etiqueta}
      </Etiqueta>
      <Pista id={id}>{pista}</Pista>
      <textarea
        {...resto}
        id={id}
        rows={rows}
        value={valor}
        onChange={(evento) => alCambiar(evento.target.value)}
        onBlur={alSalir}
        aria-invalid={error ? true : undefined}
        aria-describedby={describe(id, pista)}
        className={`mt-1.5 ${CLASES_INPUT} py-2.5 leading-normal ${error ? CLASES_ERROR : 'border-borde'}`}
      />
      <MensajeDeCampo id={`${id}-error`} error={error} />
    </div>
  )
}

type AtributosSeleccion = Omit<SelectHTMLAttributes<HTMLSelectElement>, 'id' | 'value' | 'onChange' | 'onBlur'>

export interface Opcion {
  valor: string
  texto: string
}

/** Lista desplegable nativa: en el celular abre el selector del sistema. */
export function Seleccion(
  props: Comunes &
    AtributosSeleccion & {
      valor: string
      alCambiar: (valor: string) => void
      alSalir?: () => void
      opciones: readonly Opcion[]
      /** Texto de la opción vacía; sin él no hay opción vacía. */
      vacia?: string
    },
) {
  const { id, etiqueta, error, pista, opcional, valor, alCambiar, alSalir, opciones, vacia, ...resto } = props
  return (
    <div>
      <Etiqueta para={id} opcional={opcional}>
        {etiqueta}
      </Etiqueta>
      <Pista id={id}>{pista}</Pista>
      <select
        {...resto}
        id={id}
        value={valor}
        onChange={(evento) => alCambiar(evento.target.value)}
        onBlur={alSalir}
        aria-invalid={error ? true : undefined}
        aria-describedby={describe(id, pista)}
        className={`mt-1.5 ${CLASES_INPUT} ${error ? CLASES_ERROR : 'border-borde'}`}
      >
        {vacia !== undefined && <option value="">{vacia}</option>}
        {opciones.map((opcion) => (
          <option key={opcion.valor} value={opcion.valor}>
            {opcion.texto}
          </option>
        ))}
      </select>
      <MensajeDeCampo id={`${id}-error`} error={error} />
    </div>
  )
}

/** Pocas opciones a la vista (tipo de equipo, tipo de evidencia): botones de radio grandes, fáciles de tocar. */
export function Opciones(
  props: Comunes & { valor: string; alCambiar: (valor: string) => void; opciones: readonly Opcion[] },
) {
  const { id, etiqueta, error, pista, opcional, valor, alCambiar, opciones } = props
  const nombre = useId()
  return (
    <fieldset id={id} tabIndex={-1} aria-describedby={describe(id, pista)} aria-invalid={error ? true : undefined} className="outline-none">
      <legend className="font-semibold">
        {etiqueta}
        {opcional && <span className="font-normal text-secundario"> (opcional)</span>}
      </legend>
      <Pista id={id}>{pista}</Pista>
      <div className="mt-1.5 flex flex-wrap gap-2">
        {opciones.map((opcion) => (
          <label
            key={opcion.valor}
            className={`inline-flex min-h-12 cursor-pointer items-center gap-2 rounded-md border bg-panel px-4 has-checked:border-acento has-checked:ring-1 has-checked:ring-acento has-checked:ring-inset ${error ? 'border-texto' : 'border-borde'}`}
          >
            <input
              type="radio"
              name={nombre}
              value={opcion.valor}
              checked={valor === opcion.valor}
              onChange={() => alCambiar(opcion.valor)}
              className="size-4 accent-acento"
            />
            {opcion.texto}
          </label>
        ))}
      </div>
      <MensajeDeCampo id={`${id}-error`} error={error} />
    </fieldset>
  )
}

/** Una sola casilla para aceptar o declarar algo. Quien la usa nunca la muestra ya marcada. */
export function Casilla({ id, marcada, alCambiar, error, children, ref }: {
  id: string
  marcada: boolean
  alCambiar: (marcada: boolean) => void
  error: string | undefined
  children: ReactNode
  ref?: Ref<HTMLInputElement> | undefined
}) {
  return (
    <div>
      <label className={`flex min-h-12 cursor-pointer items-start gap-3 rounded-md border bg-panel p-3 has-checked:border-acento ${error ? CLASES_ERROR : 'border-borde'}`}>
        <input
          ref={ref}
          id={id}
          type="checkbox"
          checked={marcada}
          onChange={(evento) => alCambiar(evento.target.checked)}
          required
          aria-invalid={error ? true : undefined}
          aria-describedby={`${id}-error`}
          className="mt-0.5 size-5 shrink-0 accent-acento"
        />
        <span>{children}</span>
      </label>
      <MensajeDeCampo id={`${id}-error`} error={error} />
    </div>
  )
}

/** Un archivo del celular o del computador. En el celular, las imágenes ofrecen la cámara o la galería. */
export function CampoArchivo(
  props: Comunes & { acepta: string; archivo: File | null; alCambiar: (archivo: File | null) => void; children?: ReactNode },
) {
  const { id, etiqueta, error, pista, opcional, acepta, archivo, alCambiar, children } = props
  return (
    <div>
      <Etiqueta para={id} opcional={opcional}>
        {etiqueta}
      </Etiqueta>
      <Pista id={id}>{pista}</Pista>
      <input
        id={id}
        type="file"
        accept={acepta}
        onChange={(evento) => alCambiar(evento.target.files?.[0] ?? null)}
        aria-invalid={error ? true : undefined}
        aria-describedby={describe(id, pista)}
        className={`mt-1.5 block w-full rounded-md border bg-panel p-2 text-base file:mr-3 file:min-h-11 file:cursor-pointer file:rounded-md file:border file:border-borde file:bg-fondo file:px-4 file:font-semibold file:text-texto ${error ? CLASES_ERROR : 'border-borde'}`}
      />
      {archivo && <p className="mt-1.5 text-sm text-secundario">{archivo.name}</p>}
      {children}
      <MensajeDeCampo id={`${id}-error`} error={error} />
    </div>
  )
}
