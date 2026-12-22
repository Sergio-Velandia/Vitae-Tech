# Repaso general de la Fase 4

Diagnóstico del 2026-12-21 sobre la versión `0.4.0`. No se cambió código. Se recorrió la app real con cada rol a 375, 768,
1024 y 1440 px, en oscuro y claro, con vacíos, carga y errores: 424 capturas. También se midieron los toques de un servicio y
se atacó la API con la cuenta de una clienta.

**Conclusión.** El aislamiento entre empresas resistió todo lo que se intentó. Lo que falla está en otra parte: dos problemas
de la sesión que conviene arreglar antes de publicar (hallazgos 1 y 3), y una app correcta pero larga de usar en el
celular y demasiado técnica para el cliente.

**Qué se hizo después.** El mismo día se arreglaron los hallazgos 1 a 12, 14 a 20 y 22, y se quitó todo lo de "Qué quitaría".
Del 11 y el 12 quedan el correo y la CSP para la Fase 6. El 13 se queda como está, y el 21, 23, 24 y 25 quedan pendientes. El
detalle está en [decisiones.md](decisiones.md), en "arreglos del repaso de la Fase 4". Lo que sigue es el diagnóstico
original, salvo la columna "Después" de la tabla de toques. El dueño
aprobó después las tres propuestas visuales y también están construidas: en un celular, la ficha del equipo de ejemplo pasó de
3.813 a 2.524 px de alto para el técnico y de 3.169 a 2.114 px para la clienta, con los mismos 25 toques por servicio.

## Lo que está bien y no se debe tocar

- **El aislamiento.** Con la sesión de una clienta se llamaron 36 rutas apuntando a un equipo ajeno: ninguna entregó un dato.
  El 404 de un equipo ajeno es igual al de uno que no existe. Cambiar el rol dentro del token, o quitarle la firma, da 401.
- **El historial que no se borra**, protegido también en la base, y las correcciones que resaltan la palabra que cambió.
- **La parte interna**, separada por diseño y vigilada por una prueba que recorre todas las rutas.
- **La orden de servicio en PDF.** Es la pieza con más carácter del proyecto.
- **La etiqueta de activo.** Se reconoce de inmediato y sirve para algo.
- **La ficha en el celular con el servicio en curso arriba** y el botón de la etapa que sigue.
- **Los textos de error**, que dicen qué pasó y qué hacer, y el borrador que no pierde lo escrito.

## Cuatro miradas

### Técnico en campo, con el celular en una mano

Registrar un servicio completo costó **26 toques** y unas 6 pantallas de desplazamiento, sin contar el teclado (medido a
375 px, con toda la entrada por teclado).

| Paso | Toques | Desplazamiento (pantallas) | Después: toques | Después: desplazamiento |
|---|---|---|---|---|
| Encontrar el equipo | 3 | 0 | 3 | 0 |
| Ingreso | 3 | 0 | 3 | 0 |
| Diagnóstico | 4 | 0,7 | 4 | 0,7 |
| Tratamiento con un cambio de componente | 9 | 2,7 | 8 | 1,4 |
| Una foto como evidencia | 5 | 3,0 | 5 | 1,2 |
| Entrega | 2 | 0 | 2 | 0 |
| **Total** | **26** | **6,4** | **25** | **3,3** |

Estorban sobre todo tres cosas: llegar a "Agregar evidencia", que está al final de la línea de vida; el formulario del
Tratamiento, que con un cambio mide 2.185 px de alto; y el encabezado de dos filas, que ocupa 108 px en todas las pantallas.
La parte interna no entró en la cuenta y suma otra página.

### Cliente que no sabe de tecnología

Entiende la lista, el estado y el PDF. No entiende tan bien qué significa que su equipo esté "en la etapa Diagnóstico" ni qué
le toca hacer. Lo más difícil es registrar un equipo: la app le exige procesador, RAM, almacenamiento y versión del sistema.
Quien no sepa eso no puede terminar.

### Reclutador, cinco minutos

- **Impresiona:** el banner, las decisiones con fecha y porqué, las pruebas contra PostgreSQL real, la trazabilidad y la orden
  de servicio.
- **Se ve genérico:** el panel y las listas. Quitando el nombre, podrían ser de cualquier sistema de inventario.
- **Se ve descuidado:** no hay demo en línea, no hay licencia y `decisiones.md` tiene más de 800 líneas sin índice.

### Atacante con cuenta de cliente

No vio ni cambió nada ajeno. Sí pudo:

- deducir cuánto trabajo tiene el técnico, por el número de orden consecutivo;
- registrar 40 equipos en menos de un segundo, que llenan la cola de revisión;
- dejar un servicio sin salida en la app dando de baja su propio equipo;
- convertir un token de renovación en ocho sesiones, si logra robarlo.

## Hallazgos

Gravedad: **alta**, arreglar antes de publicar; **media**, molesta o confunde; **baja**, detalle.

| N.º | Qué pasa | Dónde | A quién afecta | Gravedad | Esfuerzo | Propuesta |
|---|---|---|---|---|---|---|
| 1 | Un mismo token de renovación enviado 8 veces a la vez dio 8 sesiones válidas, y la detección de robo no saltó. | `ServicioAutenticacion.RenovarAsync`: lee y guarda sin control de concurrencia | Todos | Alta | Bajo | Gastar el token con un `UPDATE` que exija que siga activo; si no cambia ninguna fila, no emitir sesión. Con prueba de concurrencia. |
| 2 | El cliente puede dar de baja un equipo con un servicio abierto. El panel lo sigue mostrando en curso, pero la app dice "no tiene un servicio en curso" y no deja registrar más etapas. La API sí lo permite; desde la app no hay salida, y la baja no se deshace. | `EquiposController.DarDeBaja`, `RegistrarEtapa.tsx` | Técnico | Media | Bajo | Responder 409 mientras haya un servicio abierto y decirlo en la página de baja. |
| 3 | Recargar la página mientras se renueva la sesión se toma como robo y cierra todas las sesiones de la persona, en todos sus dispositivos. | El mismo método | Todos, más con mala señal | Alta | Medio | Un margen de unos segundos en el que repetir el último token no revoque todo. Se arregla junto con el 1. |
| 4 | El alta exige datos que un cliente común no conoce. | `DatosFicha`, `RegistrarEquipo.tsx` | Cliente | Alta | Medio | Al cliente pedirle solo tipo, marca, modelo, serial y qué le pasa. El técnico completa la ficha al confirmar. |
| 5 | "Agregar evidencia" está al final de la línea de vida: 3 pantallas de desplazamiento por foto. | `FichaEquipo.tsx` | Técnico | Media | Bajo | Ponerlo arriba, junto a "Registrar tratamiento". |
| 6 | Un cambio de componente muestra siempre siete campos o más, y casi nunca se usan todos. | `RegistrarEtapa.tsx` | Técnico | Media | Medio | Dejar a la vista componente, antes y después; lo demás bajo "Más datos". |
| 7 | La línea de vida va del más antiguo al más reciente: lo último queda al fondo de una página de 4.057 px. | `LineaDeVida.tsx` | Todos | Media | Bajo | En la app, lo más reciente primero. El PDF sigue en orden cronológico. |
| 8 | Las etapas no dicen qué significan para el cliente. | Ficha del cliente | Cliente | Media | Bajo | Una frase por etapa. Por ejemplo: "El técnico ya encontró la falla. Falta repararla". |
| 9 | Un cliente puede registrar equipos sin límite. | `POST /api/equipos` | Técnico | Media | Bajo | Límite de altas por usuario, como el del inicio de sesión. |
| 10 | Al cliente con un registro rechazado no se le dice qué hacer después. | Ficha de un equipo rechazado | Cliente | Media | Bajo | Un aviso con el motivo arriba y un botón para registrarlo de nuevo con los datos copiados. |
| 11 | El inicio de sesión no menciona qué hacer si se olvidó la contraseña. Y el técnico no tiene cómo recuperar la suya. | `Entrar.tsx`; RF-02 | Todos | Media | Bajo el texto, alto el correo | Cambiar el texto ya: "¿Olvidaste tu contraseña? Pídele otro enlace al técnico". Decidir el correo aparte. |
| 12 | La app no trae CSP, y las respuestas JSON con datos personales salen sin `nosniff` ni `no-store`. | API y publicación | Todos | Media | Bajo | Cabeceras para toda la API y CSP estricta en la Fase 6. |
| 13 | El número de orden es consecutivo para todos los clientes: comparando dos órdenes propias se deduce cuántos servicios hubo en medio. | `servicio.numero_orden` | Técnico | Baja | Medio | Decidirlo. Es normal en una orden de papel; la alternativa es numerar por empresa. |
| 14 | Demasiadas renovaciones (429) se muestra como "El sistema tuvo un error". | `web/src/api`, carga inicial | Todos | Baja | Bajo | Decir "Espera un momento" con los segundos que faltan. |
| 15 | Con un enlace de invitación incompleto abierto, pegar el correcto en la misma pestaña no hace nada hasta recargar. | `Invitacion.tsx`: lee el token solo una vez | Cliente nuevo | Baja | Bajo | Volver a leerlo cuando cambia la dirección. |
| 16 | "Desactivar" con un nombre largo ocupa dos líneas apretadas dentro del botón. | `43-empresa-desactivar`, 375 px | Técnico | Baja | Bajo | Botón corto, "Desactivar empresa": el nombre ya está arriba. |
| 17 | Dentro de una ficha el menú no marca ninguna sección, y "Por revisar" tampoco. | `Marcos.tsx` | Todos | Baja | Bajo | Marcar "Equipos" en todo lo que cuelga de `/equipos`. |
| 18 | "Rechazar", "Dar de baja" y "Desactivar" usan el mismo botón que las acciones normales. | Páginas de acción | Todos | Baja | Bajo | Una variante propia sin rojo: borde grueso e icono. |
| 19 | Una búsqueda sin resultados ocupa media pantalla en azul brillante. La voz del sistema pierde fuerza si aparece por algo tan normal. | `EnPagina.tsx`, `Equipos.tsx` | Todos | Baja | Bajo | Reservar el recuadro para fallas, carga y 404; la búsqueda vacía, en la base. |

### Código, pruebas y documentación

| N.º | Qué pasa | Gravedad | Esfuerzo | Propuesta |
|---|---|---|---|---|
| 20 | Los nombres de estados, etapas y campos están dos veces: `TextosPdf.cs` y `formato.ts`. Pueden separarse sin que nada avise. | Media | Bajo | Una prueba que compare los dos. |
| 21 | Tres archivos grandes con varias responsabilidades: `Usuarios.tsx` (586 líneas), `LineaDeVida.tsx` (583) y `EquiposController.cs` (506). | Media | Medio | Partirlos cuando toque cambiarlos, no antes. |
| 22 | Ninguna prueba cubría los hallazgos 1 y 2, a pesar de tener 278 en la API. Hay prueba de reuso en serie, no a la vez. | Media | Bajo | Agregar una prueba con cada arreglo. |
| 23 | Las pruebas del frontend simulan la API: si la API cambia un nombre, siguen en verde. Solo la de punta a punta lo notaría, y no pasa por todas las pantallas. | Media | Medio | Comparar los tipos del frontend con `swagger.json` en la CI. |
| 24 | La app se descarga en un solo archivo de 476 KB (142 KB comprimido), con las páginas del técnico incluidas para el cliente. | Baja | Bajo | Cargar la administración y los formularios solo al abrirlos. |
| 25 | `decisiones.md` mezcla decisiones vigentes, reemplazadas y registros de verificación. | Baja | Medio | Un índice al inicio y marcar las reemplazadas. |

**Rendimiento.** Con 5.000 equipos, la lista tarda 39 ms, la búsqueda 74 ms y "sin servicio" 496 ms. Es suficiente para un
técnico. Veinte PDF pedidos a la vez tardaron medio segundo.

## Las 5 mejoras que más valor dan por su esfuerzo

1. **Cerrar los dos problemas de la sesión juntos** (1 y 3): están en el mismo método y son lo más delicado antes de publicar.
2. **No dejar dar de baja con un servicio abierto** (2): pocas líneas, y hoy ese servicio solo se puede cerrar llamando a la API.
3. **Un alta corta para el cliente** (4): hoy es la pantalla donde más gente se quedaría a medias.
4. **"Agregar evidencia" arriba y lo más reciente primero** (5 y 7): ahorra casi todo el desplazamiento de un servicio.
5. **Una frase por etapa para el cliente** (8): solo texto, y responde la pregunta por la que entra a la app.

## Tres propuestas visuales

Son los bocetos que aprobó el dueño, no pantallas de la app. Lo construido tiene diferencias: la lista conserva el estado de cada
equipo, por ejemplo.

**1. El recorrido del servicio.** Las cuatro etapas como una barra, en el panel y en la ficha. Se lee de un vistazo y usa el
vocabulario propio de la app. Base con las palabras de la capa A.

![Boceto: dos servicios en curso, cada uno con una barra de cuatro tramos, Ingreso, Diagnóstico, Tratamiento y Entrega, con el actual resaltado y los días que lleva.](img/repaso/boceto-1-recorrido.png)

**2. El código como placa.** En la lista, el código VT sobre una tira plateada, igual a la etiqueta pegada en el equipo. Une la
pantalla con el objeto. Solo capa A, y solo en el código.

![Boceto: dos tarjetas de equipos con el código VT sobre una placa plateada, el nombre del equipo y su último servicio.](img/repaso/boceto-2-placa.png)

**3. Una línea de vida que se distingue.** Cada tipo de evento con su icono, la fecha en una columna aparte y lo más reciente
arriba. Hoy todos los eventos tienen el mismo círculo. Solo base, sin iconos médicos.

![Boceto: línea de vida con la fecha a la izquierda, un icono distinto para servicio, corrección, cambio de componente y alta, y el servicio en curso resaltado.](img/repaso/boceto-3-linea-de-vida.png)

## Qué quitaría

- **"Lo que escribes se guarda en esta pestaña hasta que lo envíes"** debajo de cada formulario. Basta decirlo al recuperar un
  borrador.
- **"Todo lo que le ha pasado al equipo, del registro a hoy"**, justo encima de "6 eventos, del más antiguo al más reciente".
- **El buscador en las listas cortas** ("Servicios en curso", "Por revisar"): ocupa más que los resultados.
- **"Imprimir las tres copias" como botón aparte.** Una sola acción "Imprimir orden" que pregunte cuántas.
- **El registro de verificaciones dentro de `decisiones.md`.** Cuántas pruebas pasaron cada día ya está en la CI.

## Qué no se revisó

- Un lector de pantalla real, Safari, Firefox ni un iPhone.
- Personas reales usando la app: lo del cliente y el reclutador es criterio propio, no una prueba con usuarios.
- La publicación: no hay servidor, dominio ni proxy todavía.
