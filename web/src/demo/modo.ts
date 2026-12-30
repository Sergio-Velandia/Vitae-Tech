/**
 * Si esta es la app de la demo pública. Se decide al compilar (`vite build --mode demo`): en la app de siempre es `false`, y el
 * compilador quita todo lo que depende de ella. La entrada sin contraseña, además, solo existe en una API en modo demo.
 */
export const ES_DEMO: boolean = import.meta.env.MODE === 'demo'
