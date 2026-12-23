import { cleanup } from '@testing-library/react'
import { afterEach, beforeEach } from 'vitest'
import { olvidarToken } from '../api/cliente.ts'
import { simularUrlsBlob } from './urlsBlob.ts'

beforeEach(simularUrlsBlob)

afterEach(() => {
  cleanup()
  olvidarToken()
  localStorage.clear()
  sessionStorage.clear()
  document.documentElement.removeAttribute('data-tema')
})
