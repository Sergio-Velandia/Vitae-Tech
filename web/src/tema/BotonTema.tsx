import { Moon, Sun } from 'lucide-react'
import { useState } from 'react'
import { aplicarTema, temaGuardado, type Tema } from './tema.ts'

export function BotonTema() {
  const [tema, setTema] = useState<Tema>(temaGuardado)
  const siguiente: Tema = tema === 'oscuro' ? 'claro' : 'oscuro'
  const texto = siguiente === 'claro' ? 'Cambiar a tema claro' : 'Cambiar a tema oscuro'

  return (
    <button
      type="button"
      aria-label={texto}
      title={texto}
      onClick={() => {
        aplicarTema(siguiente)
        setTema(siguiente)
      }}
      className="inline-flex size-11 shrink-0 items-center justify-center rounded-md text-secundario hover:text-texto"
    >
      {siguiente === 'claro' ? <Sun aria-hidden className="size-5" /> : <Moon aria-hidden className="size-5" />}
    </button>
  )
}
