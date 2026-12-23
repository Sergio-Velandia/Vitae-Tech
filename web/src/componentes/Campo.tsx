import { CircleAlert, Eye } from 'lucide-react'
import { useState, type InputHTMLAttributes, type Ref } from 'react'

type AtributosInput = Omit<InputHTMLAttributes<HTMLInputElement>, 'id' | 'value' | 'onChange' | 'onBlur' | 'type'>

interface PropsCampo extends AtributosInput {
  id: string
  etiqueta: string
  valor: string
  alCambiar: (valor: string) => void
  /** Se valida al salir del campo, no mientras se escribe. */
  alSalir?: () => void
  error?: string | undefined
  pista?: string
  tipo?: 'text' | 'email' | 'password' | 'date' | 'datetime-local'
  /** Muestra "(opcional)" junto a la etiqueta. */
  opcional?: boolean
  ref?: Ref<HTMLInputElement>
}

export const CLASES_INPUT =
  'block min-h-12 w-full rounded-md border bg-panel px-3 text-base text-texto placeholder:text-secundario'

/**
 * Campo de formulario con etiqueta visible. El error va con icono, texto y borde en los colores de la base (el rojo
 * es solo del N.º de la orden), ligado al campo con aria-describedby y anunciado con aria-live.
 */
export function Campo({ id, etiqueta, valor, alCambiar, alSalir, error, pista, tipo = 'text', opcional, ref, ...resto }: PropsCampo) {
  const idPista = `${id}-pista`
  const idError = `${id}-error`
  const describe = [pista ? idPista : null, idError].filter(Boolean).join(' ')

  return (
    <div>
      <Etiqueta para={id} opcional={opcional}>
        {etiqueta}
      </Etiqueta>
      {pista && (
        <p id={idPista} className="text-sm text-secundario">
          {pista}
        </p>
      )}
      <input
        {...resto}
        ref={ref}
        id={id}
        type={tipo}
        value={valor}
        onChange={(evento) => alCambiar(evento.target.value)}
        onBlur={alSalir}
        aria-invalid={error ? true : undefined}
        aria-describedby={describe}
        className={`mt-1.5 ${CLASES_INPUT} ${error ? 'border-texto ring-1 ring-texto ring-inset' : 'border-borde'}`}
      />
      <MensajeDeCampo id={idError} error={error} />
    </div>
  )
}

/** Etiqueta visible de un campo; los opcionales lo dicen, para no marcar con asterisco los obligatorios. */
export function Etiqueta({ para, opcional, children }: { para: string; opcional?: boolean | undefined; children: string }) {
  return (
    <label htmlFor={para} className="block font-semibold">
      {children}
      {opcional && <span className="font-normal text-secundario"> (opcional)</span>}
    </label>
  )
}

/** El error de un campo: icono y texto, anunciado al aparecer. */
export function MensajeDeCampo({ id, error }: { id: string; error: string | undefined }) {
  return (
    <p id={id} aria-live="polite" className="mt-1.5 flex min-h-0 gap-1.5 text-sm empty:mt-0">
      {error && (
        <>
          <CircleAlert aria-hidden className="mt-0.5 size-4 shrink-0" />
          <span>{error}</span>
        </>
      )}
    </p>
  )
}

/** Campo de contraseña con un botón para verla mientras se escribe (útil en el celular). */
export function CampoContrasena(props: Omit<PropsCampo, 'tipo'>) {
  const [visible, setVisible] = useState(false)
  const { id, etiqueta, valor, alCambiar, alSalir, error, pista, opcional: _opcional, ref, ...resto } = props
  const idPista = `${id}-pista`
  const idError = `${id}-error`
  const describe = [pista ? idPista : null, idError].filter(Boolean).join(' ')

  return (
    <div>
      <label htmlFor={id} className="block font-semibold">
        {etiqueta}
      </label>
      {pista && (
        <p id={idPista} className="text-sm text-secundario">
          {pista}
        </p>
      )}
      <div className="relative mt-1.5">
        <input
          {...resto}
          ref={ref}
          id={id}
          type={visible ? 'text' : 'password'}
          value={valor}
          onChange={(evento) => alCambiar(evento.target.value)}
          onBlur={alSalir}
          spellCheck={false}
          autoCapitalize="none"
          autoCorrect="off"
          aria-invalid={error ? true : undefined}
          aria-describedby={describe}
          className={`${CLASES_INPUT} pr-14 ${error ? 'border-texto ring-1 ring-texto ring-inset' : 'border-borde'}`}
        />
        <button
          type="button"
          aria-label="Mostrar contraseña"
          aria-pressed={visible}
          aria-controls={id}
          onClick={() => setVisible((v) => !v)}
          className="absolute inset-y-0.5 right-0.5 inline-flex w-11 items-center justify-center rounded-md text-secundario hover:text-texto aria-pressed:text-texto"
        >
          <Eye aria-hidden className="size-5" />
        </button>
      </div>
      <MensajeDeCampo id={idError} error={error} />
    </div>
  )
}
