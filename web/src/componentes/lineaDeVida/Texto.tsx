import { Link } from 'react-router'

/** Un texto con su nombre encima, si lo que tiene encima no lo dice ya. Los vacíos no se muestran. */
export function Texto({ nombre, children }: { nombre?: string; children: string | null | undefined }) {
  if (!children) return null
  return (
    <div className="mt-3 max-w-prose">
      {nombre && <p className="text-sm text-secundario">{nombre}</p>}
      <p className="whitespace-pre-line break-words">{children}</p>
    </div>
  )
}

export function EnlaceCorregir({ a, children }: { a: string; children: string }) {
  return (
    <Link to={a} className="mt-2 inline-flex min-h-11 items-center font-semibold underline underline-offset-4">
      {children}
    </Link>
  )
}
