# La demo

Una copia de Vitae Tech con datos inventados, para que cualquiera la pruebe sin cuenta. Hoy corre solo en este computador; se publica en la
Fase 6.

## Verla en este computador

Necesitas Docker y las dependencias de `web/` instaladas (`npm ci`).

```bash
cd web
npm run demo          # http://localhost:5180, se reinicia cada 2 horas
npm run demo -- 3     # cada 3 minutos, para ver el reinicio
npm run demo -- parar # la borra, si quedó arriba al cerrar la terminal
```

Ctrl + C la detiene y borra sus contenedores. Puede estar abierta a la vez que la aplicación de siempre (5173 y 8080): son otra API, otro
servidor de PostgreSQL y otra red. Si entras a las dos en el mismo navegador, la sesión de una reemplaza a la de la otra, porque las dos están
en `localhost`. Usa una ventana de incógnito para la demo.

## Qué puede hacer un visitante

- Entrar como técnico o como cliente con un botón, sin contraseña.
- Escanear la etiqueta de la entrada: abre ese equipo después de elegir el papel. En local el QR lleva a `localhost`, así que un celular no lo
  abre; el enlace de debajo hace lo mismo en el computador.
- Registrar y revisar equipos, atender servicios, corregir, guardar la parte interna, dar de baja y trasladar.
- Mirar la administración, sin cambiarla.

No puede subir archivos ni tocar cuentas, empresas, invitaciones o borrados de datos. Todos comparten los mismos datos: el aviso de arriba lo
dice en todas las páginas, con la hora del próximo reinicio.

| Límite | Valor | Cómo se cambia |
|---|---|---|
| Tiempo entre reinicios | 120 minutos | `Demo__MinutosEntreReinicios` |
| Peticiones de un visitante (su IP) por minuto | 240 | `Demo__PeticionesPorMinuto` |
| Registros de un visitante entre reinicios | 40 | `Demo__RegistrosPorVisitante` |
| Registros de todos entre reinicios | 300 | `Demo__RegistrosPorReinicio` |

## Por qué no puede borrar una base real

El reinicio borra todo lo que hay en su base. Para que lo haga tienen que cumplirse las cinco condiciones a la vez:

1. `Demo__Habilitada=true`. Viene apagada y nada la enciende sola. El reinicio no es una ruta: nadie lo puede llamar.
2. La API solo conoce `ConnectionStrings__Demo`. Si además encuentra `ConnectionStrings__Postgres`, no arranca.
3. El nombre de la base termina en `_demo`.
4. La base tiene una marca que PostgreSQL solo deja poner si no hay personas ni empresas.
5. PostgreSQL rechaza vaciar cualquier tabla si faltan la marca o el nombre.

Se comprueban antes de migrar y otra vez dentro de la transacción que borra. Si la configuración es dudosa, por ejemplo, si hay opciones de la demo pero
no está activada, la API tampoco arranca, y dice por qué.

**Límite honesto:** quien administra el servidor de PostgreSQL siempre puede quitar un trigger. Por eso la demo tiene su propio servidor, con otra
contraseña, y el de la base real no es alcanzable desde ella.

## Si el reinicio ocurre mientras alguien la usa

Las peticiones que ya iban terminan antes, y las nuevas esperan cerca de un segundo. La sesión se cierra, y la persona vuelve a la entrada con la
explicación. Si el reinicio falla, los datos quedan como estaban y se intenta de nuevo al minuto.

Funciona con una sola instancia de la API: la espera y los cupos viven en su memoria.
