import { describe, expect, it } from 'vitest'
import { codigoDeEquipo, destinoSeguro, INICIO, rutaEntrar } from './volver.ts'

describe('destino después de iniciar sesión', () => {
  it.each([
    ['/equipos/VT-TREB0001', '/equipos/VT-TREB0001'],
    ['/equipos?pagina=2', '/equipos?pagina=2'],
    ['/', '/'],
  ])('vuelve a %s', (volver, esperado) => {
    expect(destinoSeguro(volver)).toBe(esperado)
  })

  it.each([
    null,
    '',
    'equipos',
    'https://otro-sitio.example/equipos',
    '//otro-sitio.example/equipos',
    '/\\otro-sitio.example',
    '/\t/otro-sitio.example',
    'javascript:alert(1)',
    '/entrar',
    '/entrar?volver=/equipos',
    '/invitacion',
  ])('no sale de la aplicación ni vuelve al acceso con %j', (volver) => {
    expect(destinoSeguro(volver)).toBe(INICIO)
  })

  it('arma la ruta de inicio de sesión con el regreso y el motivo', () => {
    expect(rutaEntrar('/equipos/VT-TREB0001')).toBe('/entrar?volver=%2Fequipos%2FVT-TREB0001')
    expect(rutaEntrar('/equipos', true)).toBe('/entrar?motivo=sesion-terminada')
    expect(rutaEntrar('/')).toBe('/entrar')
  })

  it('reconoce la ficha de un equipo, que es lo que abre el QR', () => {
    expect(codigoDeEquipo('/equipos/VT-TREB0001')).toBe('VT-TREB0001')
    expect(codigoDeEquipo('/equipos/VT-TREB0001?x=1')).toBe('VT-TREB0001')
    expect(codigoDeEquipo('/equipos/nuevo')).toBeNull()
    expect(codigoDeEquipo('/equipos')).toBeNull()
  })
})
