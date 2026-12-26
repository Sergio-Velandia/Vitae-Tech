// Lo que ve quien guarda sobre unos datos que ya cambiaron: qué cambió, campo por campo, y qué pasa con lo que escribió. No es
// un error: nada se perdió ni se guardó todavía. Recibe el foco para que nadie vuelva a guardar sin leerlo.
import { Copy, GitCompareArrows } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import type { CampoQueCambio, Conflicto } from '../utilidades/vigencia.ts'
import { Aviso } from './Aviso.tsx'
import { Boton } from './Boton.tsx'
import { TextoComparado } from './TextoComparado.tsx'

export function AvisoDeConflicto({ conflicto, escrito }: { conflicto: Conflicto; escrito: string }) {
  const caja = useRef<HTMLElement>(null)
  useEffect(() => {
    if (conflicto) caja.current?.focus()
  }, [conflicto])
  const impedimento = 'impedimento' in conflicto ? conflicto.impedimento : null
  return (
    <section
      ref={caja}
      tabIndex={-1}
      aria-labelledby="conflicto"
      className="mb-6 rounded-md border-2 border-acento bg-panel p-4"
    >
      <h2 id="conflicto" className="flex gap-2.5 text-lg font-semibold">
        <GitCompareArrows aria-hidden className="mt-0.5 size-5 shrink-0 text-acento" />
        {impedimento ? 'Ya no se puede guardar' : 'Los datos cambiaron mientras escribías'}
      </h2>
      {impedimento ? (
        <>
          <p className="mt-2">{impedimento}</p>
          {escrito && <CopiarLoEscrito texto={escrito} />}
        </>
      ) : (
        <QueCambio campos={(conflicto as { campos: CampoQueCambio[] }).campos} />
      )}
    </section>
  )
}

function QueCambio({ campos }: { campos: CampoQueCambio[] }) {
  if (campos.length === 0) {
    return (
      <p className="mt-2">
        Todavía no se guardó nada, y lo que escribiste sigue aquí. Lo que cambió no está en este formulario: pudo ser la foto o algo
        en la línea de vida. Si no afecta lo que ibas a hacer, vuelve a guardar.
      </p>
    )
  }
  return (
    <>
      <p className="mt-2">Todavía no se guardó nada, y lo que escribiste sigue aquí. Revisa qué cambió y vuelve a guardar.</p>
      <dl className="mt-3 divide-y divide-borde/50">
        {campos.map((campo) => (
          <div key={campo.clave} className="py-3 last:pb-0">
            <dt className="font-semibold">{campo.nombre}</dt>
            <TextoComparado antes={campo.alAbrir} ahora={campo.ahora} nombreAntes="Cuando abriste" />
            {campo.escrito !== undefined && (
              <dd className="break-words whitespace-pre-line">
                <span className="text-secundario">Lo que escribiste: </span>
                {campo.escrito}
              </dd>
            )}
            {campo.delFormulario && (
              <dd className="text-sm text-secundario">
                {campo.escrito === undefined
                  ? 'No lo habías tocado: el formulario ya tiene el valor nuevo.'
                  : campo.escrito === campo.ahora
                    ? 'Escribiste lo mismo que ya tiene.'
                    : 'Si guardas, queda lo que escribiste.'}
              </dd>
            )}
          </div>
        ))}
      </dl>
    </>
  )
}

function CopiarLoEscrito({ texto }: { texto: string }) {
  const [resultado, setResultado] = useState<'copiado' | 'error' | null>(null)
  async function copiar() {
    try {
      await navigator.clipboard.writeText(texto)
      setResultado('copiado')
    } catch {
      setResultado('error')
    }
  }
  return (
    <>
      <p className="mt-2">Lo que escribiste no se guardó. Sigue en el formulario: cópialo si lo necesitas.</p>
      <Boton variante="secundario" className="mt-3" onClick={() => void copiar()}>
        <Copy aria-hidden className="size-5" />
        {resultado === 'copiado' ? 'Texto copiado' : 'Copiar lo que escribí'}
      </Boton>
      <p className="sr-only" aria-live="polite">
        {resultado === 'copiado' ? 'Texto copiado.' : ''}
      </p>
      <Aviso>{resultado === 'error' ? 'No se pudo copiar solo. Selecciona el texto en el formulario y cópialo.' : null}</Aviso>
    </>
  )
}
