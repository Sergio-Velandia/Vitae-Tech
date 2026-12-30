// "Antes" y "Ahora" de un campo corregido, con lo que salió tachado y lo que entró subrayado. No depende del color:
// tachado y subrayado se ven en los dos temas, y los lectores de pantalla oyen "quitado" y "agregado".
import { Fragment } from 'react'
import { comparar, type Tramo } from '../utilidades/diferencias.ts'
import { TARJETA } from './tarjeta.ts'

function Tramos({ tramos }: { tramos: Tramo[] }) {
  return tramos.map((tramo, i) => {
    if (tramo.tipo === 'igual') return <Fragment key={i}>{tramo.texto}</Fragment>
    const quitado = tramo.tipo === 'quitado'
    const Etiqueta = quitado ? 'del' : 'ins'
    // El espacio del final queda fuera de la marca, para que el subrayado no se alargue.
    const texto = tramo.texto.trimEnd()
    return (
      <Fragment key={i}>
        <Etiqueta
          className={
            quitado
              ? 'text-secundario line-through decoration-2'
              : 'font-semibold underline decoration-acento decoration-2 underline-offset-4'
          }
        >
          <span className="sr-only">{quitado ? '[quitado: ' : '[agregado: '}</span>
          {texto}
          <span className="sr-only">]</span>
        </Etiqueta>
        {tramo.texto.slice(texto.length)}
      </Fragment>
    )
  })
}

/** Un campo corregido dentro de un <dl>: su nombre, lo que había y lo que quedó. */
export function CampoComparado({ nombre, antes, ahora }: { nombre: string; antes: string; ahora: string }) {
  return (
    <div className={`p-3 ${TARJETA}`}>
      <dt className="font-semibold">{nombre}</dt>
      <TextoComparado antes={antes} ahora={ahora} />
    </div>
  )
}

interface PropsTexto {
  antes: string
  ahora: string
  nombreAntes?: string
  nombreAhora?: string
}

/** Dos <dd>: van dentro de un <dl> con el nombre del campo en su <dt>. */
export function TextoComparado({ antes, ahora, nombreAntes = 'Antes', nombreAhora = 'Ahora' }: PropsTexto) {
  const comparacion = comparar(antes, ahora)
  return (
    <>
      <dd className="break-words whitespace-pre-line">
        <span className="text-secundario">{nombreAntes}: </span>
        {comparacion ? <Tramos tramos={comparacion.antes} /> : antes}
      </dd>
      <dd className="break-words whitespace-pre-line">
        <span className="text-secundario">{nombreAhora}: </span>
        {comparacion ? <Tramos tramos={comparacion.ahora} /> : ahora}
      </dd>
    </>
  )
}
