import { cleanup, configure } from '@testing-library/react'
import { afterEach, beforeEach } from 'vitest'
import { olvidarToken } from '../api/cliente.ts'
import { simularUrlsBlob } from './urlsBlob.ts'

// Cuánto espera `findBy…` y `waitFor` a que algo aparezca. El segundo que traen por defecto no alcanza con el computador ocupado;
// si aparece antes, no se espera de más.
configure({ asyncUtilTimeout: 15_000 })

beforeEach(simularUrlsBlob)

afterEach(() => {
  cleanup()
  olvidarToken()
  localStorage.clear()
  sessionStorage.clear()
  document.documentElement.removeAttribute('data-tema')
})

// jsdom no dibuja: no tiene a dónde subir. Que suba de verdad lo comprueba web/e2e.
Element.prototype.scrollIntoView = () => undefined
