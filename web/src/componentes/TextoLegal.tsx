// El aviso y la política llegan de la API en un formato mínimo: "## " es un título, "- " una lista, "> " una nota, "| nombre | valor |" una fila de
// datos y lo demás, párrafos separados por una línea vacía. Todo se pinta como texto: nada de lo que llega se interpreta como HTML.
import { Info } from 'lucide-react'
import type { ReactNode } from 'react'
import { TARJETA } from './tarjeta.ts'

function bloque(texto: string, Titulo: 'h2' | 'h3'): ReactNode {
  const lineas = texto.split('\n')
  if (texto.startsWith('## ')) return <Titulo className="pt-3 text-xl font-semibold">{texto.slice(3)}</Titulo>
  if (texto.startsWith('> ')) {
    return (
      <p className="flex gap-2.5 rounded-md border border-borde p-3">
        <Info aria-hidden className="mt-0.5 size-5 shrink-0" />
        <span>{lineas.map((l) => l.replace(/^> /, '')).join(' ')}</span>
      </p>
    )
  }
  if (texto.startsWith('- ')) {
    return (
      <ul className="list-disc space-y-1.5 pl-5">
        {lineas.map((l) => (
          <li key={l}>{l.replace(/^- /, '')}</li>
        ))}
      </ul>
    )
  }
  if (texto.startsWith('| ')) return <FilasDeDatos filas={lineas.map((l) => l.replace(/^\| | \|$/g, '').split(' | '))} />
  return <p>{lineas.join(' ')}</p>
}

/** Datos cortos con su nombre: en filas se encuentran de un vistazo. */
function FilasDeDatos({ filas }: { filas: string[][] }) {
  return (
    <dl className={`divide-y divide-borde/40 px-4 sm:px-5 ${TARJETA}`}>
      {filas.map(([nombre, ...valor]) => (
        <div key={nombre} className="py-3 sm:grid sm:grid-cols-[10rem_minmax(0,1fr)] sm:gap-x-6">
          <dt className="font-semibold">{nombre}</dt>
          <dd className="text-secundario">{valor.join(' | ')}</dd>
        </div>
      ))}
    </dl>
  )
}

/** `nivel`: el de los títulos del texto, para que sigan al título de la página o de la tarjeta donde va. */
export function TextoLegal({ children, nivel }: { children: string; nivel: 2 | 3 }) {
  return (
    <div className="space-y-3 break-words">
      {children.split(/\n{2,}/).map((texto, i) => (
        <div key={`${i} ${texto.slice(0, 20)}`}>{bloque(texto.trim(), nivel === 2 ? 'h2' : 'h3')}</div>
      ))}
    </div>
  )
}
