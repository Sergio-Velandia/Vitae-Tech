import { cleanup } from '@testing-library/react'
import { afterEach } from 'vitest'
import { olvidarToken } from '../api/cliente.ts'

afterEach(() => {
  cleanup()
  olvidarToken()
  localStorage.clear()
  sessionStorage.clear()
  document.documentElement.removeAttribute('data-tema')
})
