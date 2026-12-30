# Registro de cambios

Todos los cambios importantes de Vitae Tech quedan aquí. El formato sigue
[Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y el proyecto usa
[versionado semántico](https://semver.org/lang/es/).

## [Sin publicar]

## [0.5.0] - 2026-12-29

Fase 5: legal, traslado de equipos, demo y pulido.

Trae siete migraciones: `VersionDeEmpresaYUsuario`, `EmpresaEnElHistorial`, `Traslado`, `AvisosYAutorizaciones`, `Supresiones`,
`MedioDeLaSolicitud` y `MarcaDemo`. En Development se aplican al arrancar: saca una copia de tu base antes de actualizar. `MedioDeLaSolicitud` borra para siempre los
motivos que se escribieron a mano en las solicitudes de borrado, porque podían llevar el nombre de la persona.

### Cambios incompatibles

- Corregir, confirmar, rechazar, dar de baja, cambiar la foto y registrar un tratamiento exigen `versionEquipo`; editar una
  empresa o un usuario exige `version`. Es la que devuelve cada equipo, empresa y usuario. Si falta, 400; si ya no es la
  vigente, 409 con `codigo: "version_desactualizada"`.
- Los equipos ya no traen `registradoPor`. En un cambio de componente que movió una pieza, `equipoCodigo`, `servicioId` y
  `numeroOrden` llegan vacíos si el otro equipo hoy es de otra empresa.
- `registradoEn` llega vacío a la empresa que recibió el equipo en un traslado: es de cuando era de otra. Para todos,
  `enLaEmpresaDesde` dice desde cuándo está en su empresa.
- Un equipo trasladado no admite un servicio con fecha anterior a su llegada, ni corregir una fecha para que cruce el traslado.
- Un cliente que no ha autorizado el uso de sus datos recibe 403 con `codigo: "autorizacion_pendiente"` en todas las rutas con
  sesión, menos `GET /api/auth/me` y `POST /api/privacidad/autorizacion`. Los clientes que ya existían lo verán una vez.
- Crear un cliente exige `personaAutorizo: true`, y aceptar una invitación, `versionAviso` y `acepto` si la persona no ha autorizado.
- Fuera de Development, la API no arranca si se activa `App__Tecnico__MostrarNit`, `MostrarDomicilio` o `MostrarDireccion` y falta ese dato.
- Una dirección de la API que no existe responde 404 también sin sesión. Antes respondía 401.
- Una contraseña nueva se rechaza si es fácil de adivinar, aunque tenga 12 caracteres. Las que ya existen siguen sirviendo.
- Una solicitud de borrado lleva `medio` (`correo`, `telefono`, `en_persona` u `otro_medio`) en vez de `motivo`, y ya no se edita. Cerrarla sin
  haber borrado nada responde 409 con `codigo: "sin_borrados"`, salvo con `?sinBorrar=true`.

### Seguridad

- **Contraseñas.** Mínimo 12 caracteres, sin exigir símbolos. Se rechazan las muy usadas, las secuencias, las que repiten lo mismo y las que
  llevan el nombre, el correo o "vitae", y se dice por qué. La barra de fuerza de la app es un cálculo aproximado y lo dice. La API aplica la
  misma regla. La lista de claves comunes es propia y corta: no es una base de contraseñas filtradas.
- **La política pública solo muestra el nombre comercial y el correo del técnico.** El NIT, el teléfono, el domicilio y la dirección salen si se
  activa cada uno (`App__Tecnico__Mostrar…`). También se ocultan en las versiones anteriores.
- El enlace de una invitación no se pierde al ir a leer la política y volver, y sigue sin guardarse en el navegador.

### Agregado

- **Demo que se reinicia sola (RF-22),** con su propia base: `npm run demo`. Se entra como técnico o como cliente sin contraseña, y un aviso
  fijo dice que otros ven lo escrito y a qué hora se borra. No admite archivos ni cambios en cuentas, empresas o borrados, y limita las
  peticiones y los registros. En la aplicación de siempre no existe nada de esto. Guía: `docs/demo.md`.
- **Calendario propio en todos los campos de fecha:** en español, dd/mm/aaaa y con la semana desde el lunes. La fecha también se escribe a mano,
  el mes y el año se cambian de una vez y todo se puede usar con el teclado o un lector de pantalla. En una pantalla táctil sale el del
  teléfono. Pesa unos 3 kB, sin ninguna librería, y solo se descarga con los formularios.
- La entrada de la demo dice qué es Vitae Tech y muestra la etiqueta de un equipo: su QR abre ese equipo, y si no hay sesión, primero se elige
  el papel. Al final, quién la hizo, con su portafolio y el código.
- En el panel, "Más de seis meses sin servicio" trae el botón "Abrir servicio".
- PostgreSQL rechaza vaciar cualquier tabla (`TRUNCATE`) de una base que no sea la de la demo.
- **`/privacidad` más fácil de leer:** resumen en cuatro fichas, índice que marca la sección (desplegable en el celular), datos en filas, botón
  "Volver" y el acceso a "Borrar mis datos" siempre a la vista.
- **Autorizar y crear la contraseña** en una tarjeta con lo esencial, "¿Por qué te lo pedimos?" y el aviso completo desplegable. La casilla, que
  nunca viene marcada, y el botón se ven sin bajar.
- Pie completo en las páginas públicas. Dentro de la app sigue el delgado.
- Al cerrar una solicitud de borrado, la app avisa si no se borró nada y si quedan textos con el dato sin marcar.
- Al borrar los datos de una persona, la app sugiere buscar su nombre completo y su correo, avisa si se busca solo una parte del nombre y, antes
  de borrar la cuenta, recomienda buscar en los textos.
- En el PDF del historial, un servicio que pasa a otra página la empieza con "Servicio N.º X, continuación".
- La barra de la contraseña cambia de color según la fuerza. El texto sigue diciendo lo mismo: el color no es la única señal.
- **Borrar los datos de una persona (RF-21), solo el técnico.** Registra la solicitud, con su fecha límite, busca el dato en todos los textos,
  ve cómo quedaría cada uno y borra solo los que elige. En su lugar queda "[dato personal borrado]", también en el PDF. Una foto o un archivo
  se reemplaza completo, y una cuenta pasa a "Persona eliminada". Sirve para quien no tiene cuenta. No se puede deshacer.
- Constancia de cada borrado: quién, cuándo y dónde, nunca qué decía. Lo demás del historial no cambia, y PostgreSQL rechaza cualquier otra
  modificación.
- Guía para lo que queda fuera de la app: `docs/borrar-los-datos-de-una-persona.md`.
- **Aviso de privacidad, política y autorización.** Un cliente lee un aviso corto y lo autoriza, con una casilla que nunca viene
  marcada, al crear su contraseña o al entrar. Queda guardado qué versión autorizó, cuándo y cómo. Si cambia algo importante, se le
  vuelve a pedir; si es una corrección de redacción, no. Los dos textos son borradores, pendientes de revisión por una persona
  calificada.
- Página `/privacidad`, con la política y cómo pedir que se borren los datos. Se abre sin cuenta, desde el pie de cada página.
- Un enlace de invitación vencido se avisa al abrirlo, antes de escribir la contraseña.
- **Trasladar un equipo a otra empresa (RF-20), solo el técnico.** La empresa nueva ve cómo llegó, la ficha revisada y lo que pase
  después; la anterior deja de verlo. A quién está asignado, para qué, dónde y a qué horas se usa, el código interno, las licencias,
  el antivirus y la foto no pasan. La app propone en el diagnóstico los componentes cambiados, con su tipo y su fecha. La etiqueta
  pegada en el equipo sigue sirviendo.
- Dos avisos del traslado: antes de empezar, que los trabajos sin anotar se registran primero; y al corregir algo de cuando el equipo
  era de otra empresa, que el PDF para esa empresa no lo incluirá.
- PDF para la empresa anterior, al terminar el traslado o después: su historial y la ficha como estaban ese día. No dice que hubo un
  traslado y va sin el QR.
- Si alguien cambió los datos mientras escribías, la app te muestra qué cambió, campo por campo, y conserva lo que escribiste y
  el archivo que elegiste. Lo que no habías tocado toma el valor nuevo. Nada se vuelve a enviar solo.
- Si la acción ya no se puede hacer (por ejemplo, alguien dio de baja el equipo), la app dice por qué y deja copiar lo escrito.
- La app y la API comparten contrato: `npm run contrato` genera los tipos desde `swagger.json`, el build falla si la app espera
  otra cosa y la CI falla si la API cambió y no se regeneraron.
- Índice por tema en `docs/decisiones.md`, y una nota en cada decisión que cambió después.

### Cambiado

- La administración y los formularios se descargan al abrirlos: la primera carga baja de 170 a 146 kB. Si una parte no se puede descargar,
  por ejemplo porque se publicó otra versión, la app ofrece recargar y el borrador sigue ahí.
- El contenido va centrado en toda la app. En computador, los campos cortos van en dos columnas y el botón del formulario se ve sin bajar, salvo
  cuando antes hay algo que leer: el último repaso, una baja o un rechazo.
- Los PDF llevan la marca y su azul, la ficha en dos columnas y los mismos estados y textos de la app. El sello de una orden abierta dice EN CURSO,
  como la app; antes decía EN REVISIÓN.
- Edición 2 del aviso y de la política: explica cómo se guarda la contraseña en vez de decir "cifrada". Es una corrección de redacción y no vuelve
  a pedir la autorización. La edición 1 se conserva igual.
- Los ejemplos del buscador y del inicio de sesión usan un código inventado, que ningún equipo puede tener.
- PostgreSQL ya no escribe en sus registros el contenido de la fila cuando falla una operación (`log_error_verbosity=terse`). Antes, un correo
  repetido quedaba escrito ahí.
- Cada evento y cada archivo guarda la empresa que tenía el equipo cuando pasó, y un cliente solo ve los de su empresa.
- El PDF del historial trae solo lo de la empresa que hoy tiene el equipo, también si lo saca el técnico: ese documento es para
  ella. Si hay registros de otra, lo dice sin contarlos.
- La orden de un servicio anterior a un traslado sigue a nombre de la empresa que lo llevó, con los datos de entonces.
- En los formularios por pasos, al avanzar queda a la vista el título del paso, y al volver, el punto y el botón donde estabas.
  Antes la página subía hasta el encabezado.
- El último paso del traslado avisa, antes del botón, que no se puede deshacer.
- En el tema oscuro, el pie pasa a un gris apagado con texto claro: el gris del banner brillaba demasiado. El tema claro no
  cambia.
- Swagger marca como opcionales los datos que pueden faltar, por ejemplo la ficha técnica de un equipo pendiente.
- `npm run e2e` levanta su propia API y su propia base, y las borra al terminar: ya no escribe en la de desarrollo.
- Las pruebas de la app no fallan si el computador está ocupado.

### Corregido

- En el panel, a 1024 px de ancho, la palabra "Entrega" del recorrido se salía de la tarjeta.
- En la ficha, el Diagnóstico ya no repite su nombre como título y como etiqueta.
- Una solicitud cerrada ya no dice "Todavía no se ha borrado nada", y lo que quedó guardado ya no parece editable.
- La empresa que recibía un equipo veía cuándo se registró con la anterior, en la ficha, la lista y el PDF. Ahora ve desde cuándo
  está en la suya.
- Un formulario abierto desde antes, o un borrador recuperado, podía devolver a su valor viejo lo que otra persona ya había
  corregido, sin avisar.
- Guardar los datos de una empresa abierta desde antes la reactivaba si alguien la había desactivado.

## [0.4.0] - 2026-12-23

Fase 4 de 8: vistas y PDF. Reúne lo de `0.4.0-beta.1` y lo que faltaba: las correcciones y la administración en la app, el
panel del técnico y las pruebas de punta a punta. Trae dos migraciones nuevas, que en Development se aplican al arrancar.

### Cambios incompatibles

- `GET /api/equipos/{id}/historial.pdf` responde 409 si el equipo está pendiente o se rechazó: sus datos no están
  confirmados. La app no ofrece el botón en esos casos.
- `POST /api/equipos` con la sesión de un cliente ya no acepta la ficha técnica ni el código VT, y exige `queLePasa`. El
  serial es opcional. Para el técnico no cambia.

### Seguridad

- Renovar la sesión es atómico: varias renovaciones a la vez con el mismo token dan una sola sesión. Antes, cada una creaba
  la suya.
- Recargar la página durante una renovación ya no cierra la sesión, aunque la respuesta se pierda: durante 10 segundos, el
  token recién usado devuelve la misma sesión. Pasado ese margen sigue contando como robo.
- Abrir un dispositivo al que ya se le había cerrado la sesión solo pide iniciarla de nuevo. Antes se tomaba como otro robo y
  cerraba también las sesiones nuevas. Reusar un token ya canjeado sigue cerrando todo.
- Un cliente registra hasta 20 equipos por hora (`LimiteIntentos:AltasPorHora`): pasado ese cupo, 429 con los
  minutos que faltan.
- Todas las respuestas llevan `X-Content-Type-Options: nosniff`, y las de `/api`, `Cache-Control: no-store`.

### Agregado

- Correcciones en el frontend, solo para el técnico, cada una en su página y con motivo: los datos del equipo (con los
  mismos pasos del alta), el texto y la fecha de una etapa registrada, y un cambio de componente. Se abren desde la
  ficha ("Corregir datos del equipo") y desde cada etapa y cada cambio de la línea de vida, en equipos activos o de
  baja. Un último paso, "Revisa la corrección", muestra solo lo que cambia; si nada cambia, no deja seguir.
- Lo que cambió en una corrección se resalta palabra por palabra, en la línea de vida y en la revisión: lo que sale
  va tachado y lo que entra subrayado, sin rojo y con "quitado" y "agregado" para los lectores de pantalla. Si cambió
  casi todo, se muestran los dos textos sin marcas.
- "Ajustar los datos y confirmar" en la ficha de un equipo pendiente: el técnico corrige lo que el cliente escribió
  mal y lo confirma en el mismo paso, sin que aparezca como una corrección en la línea de vida.
- Administración, en un menú solo del técnico:
  - empresas: crear, editar, desactivar y reactivar;
  - usuarios: crear clientes (sin contraseña), editar el nombre y el correo, desactivar y reactivar. La propia cuenta
    no se puede desactivar. Un segundo técnico se sigue creando por Swagger;
  - empresas de cada cliente: asignar y quitar;
  - enlace de invitación: se muestra una vez, con su vencimiento y un botón para copiarlo, y nunca se guarda en el
    navegador. Sirve también para quien olvidó su contraseña. Sin una empresa activa, la página pide asignarla antes.
- Para el cliente, las páginas de corrección y de administración no existen y no piden nada a la API.
- Panel, la página de inicio del técnico: los equipos por revisar, los servicios en curso (con el botón de la etapa que
  sigue) y los equipos activos con más de seis meses sin servicio (RF-18). Cada lista abre su versión completa.
- La lista de equipos muestra el último servicio de cada uno, o que nunca tuvo, para los dos roles (RF-15).
- El técnico busca por código, serial, código interno, marca, modelo, empresa o a quién está asignado, sin distinguir
  mayúsculas ni tildes (RF-16). El cliente sigue buscando por código, dentro de sus empresas.
- En la API, `GET /api/equipos` acepta `atencion=en_curso` y `atencion=sin_servicio`, y cada equipo trae
  `ultimoServicio`.
- La lista de equipos va separada por empresa para quien tiene varias, con "Ver solo esta empresa" (RF-15).
- Una pieza que pasa de un equipo a otro queda en la línea de vida y en el PDF de los dos. Al registrar un cambio de
  hardware, el técnico puede decir de qué equipo salió la pieza nueva y a cuál fue la retirada.
- Pruebas de punta a punta con la app, la API y la base reales, y una revisión de accesibilidad AA en los dos temas. Corren
  en la CI.
- axe-core en la revisión de accesibilidad de la CI, con las reglas A y AA. Es solo una dependencia de desarrollo.
- `docs/trazabilidad.md`: dónde se cumple cada requisito y qué prueba lo demuestra.
- `docs/recuperar-el-acceso-del-tecnico.md`: cómo recupera su acceso el técnico mientras la app no envía correos.
- Datos de ejemplo con la foto del equipo y dos evidencias, dibujadas al sembrar la base.
- Guía de estudio (`docs/guia-de-estudio.md`): diez temas del proyecto, con sus archivos y preguntas de entrevista.

### Cambiado

- "Imprimir orden" es un solo botón: al técnico le pregunta si quiere la copia del cliente o las tres.
- Menos texto y menos controles: sin la nota del borrador debajo de cada formulario y sin buscador en las listas cortas por
  atender.
- Una búsqueda sin resultados y una lista vacía van en el estilo de la app. El recuadro azul queda para la carga, las fallas
  y las páginas que no existen.
- Rechazar, dar de baja y desactivar tienen su propio botón, con borde grueso e icono, para no confundirlos con los demás.
- El menú marca "Equipos" en las fichas, en sus acciones y en "Por revisar".
- Demasiadas peticiones seguidas (429) se muestran como "Espera un momento", con los segundos que faltan, y no como un error
  del sistema.
- El inicio de sesión dice qué hacer si se olvidó la contraseña: pedirle otro enlace al técnico.
- Un registro rechazado muestra arriba el motivo del técnico y un botón para registrar el equipo de nuevo con los datos
  copiados.
- El cliente registra un equipo en una sola página: tipo, marca, modelo, serial si lo encuentra y qué le pasa. El técnico
  completa la identificación y la ficha al confirmar, y lo que contó el cliente llega como propuesta de lo que busca. Sin
  serial o código interno y sin la ficha completa, un equipo no se confirma.
- "Agregar evidencia" va arriba en la ficha, junto a la etapa que sigue, y no al final de la línea de vida. En la API,
  `ultimoServicio` trae también el `id` del servicio.
- Un cambio de componente pide solo si es hardware o software, qué cambió, lo que había y lo que quedó. La ficha y los otros equipos van en
  "Más datos", con un resumen siempre a la vista.
- En la app, la línea de vida empieza por lo más reciente (`GET /api/equipos/{id}/historial?orden=reciente`). El PDF y la
  API sin ese parámetro siguen en orden cronológico.
- La ficha le explica al cliente en qué va su servicio con una frase por etapa: qué ya pasó y qué falta.
- En la ficha, el servicio en curso va arriba para los dos roles, con un enlace a su lugar en la línea de vida. En el
  celular y la tableta, la ficha técnica, la etiqueta y la foto van plegadas.
- El servicio en curso muestra su recorrido: las cuatro etapas en una barra, con la actual resaltada, en el panel y arriba en
  la ficha. El técnico ve además cuántos días lleva. El cliente ve la frase que explica la etapa.
- La línea de vida ocupa mucho menos: cada evento es una línea con su fecha, su icono, su título y un resumen, y el detalle se
  abre al tocarla. El servicio en curso empieza abierto. En un celular, la ficha del equipo de ejemplo es un tercio más corta.
- En las listas y en el panel, el código VT va sobre una placa plateada, como la etiqueta pegada en el equipo.
- El panel muestra cada equipo en su tarjeta. Sus tres secciones empiezan con su título y la cantidad, que en el celular
  se quedan arriba al bajar, y "Por revisar" se destaca con el color de acento. En el celular, los botones ocupan todo el ancho.
- Encabezado azul en toda la app y en el inicio de sesión, con la placa "VT" y el nombre en la letra del banner. La sección
  activa lleva la línea con el punto de la línea de vida. En el celular ocupa menos que antes.
- Un pie con la versión al final de cada página.
- En el celular, el botón de buscar es una lupa en la misma fila del campo.
- La ficha y la administración usan las mismas tarjetas, que contrastan con la página en el tema claro.
- PDF del historial: lo encabezan los datos del técnico (`App__Tecnico__*`), como en la orden, y Vitae Tech pasa al pie.
  Empieza con un resumen de los servicios, trae el QR del equipo con su enlace y marca en las correcciones solo las palabras
  que cambiaron: tachado lo que se quitó, en negrita y subrayado lo que se agregó.
- Agregar o cambiar la foto se titula "Foto agregada" o "Foto cambiada" en la app y en el PDF; "Corrección" queda para
  los errores.
- La línea de vida y el PDF dicen quién registró un evento solo si no fue el técnico.
- El inicio de sesión muestra en escritorio una etiqueta de ejemplo, "Cerrar sesión" es más discreto y la vista previa
  de una evidencia tiene un alto máximo.
- En el menú del técnico, "Panel" reemplaza a "Por revisar": la cola se abre desde el panel.
- El estado de cada equipo en la lista es una etiqueta con icono, texto y borde.
- Al cerrar sesión, el inicio de sesión ya no ofrece volver a la página anterior. Si la sesión vence o se entra por el
  QR, el regreso se mantiene.

### Corregido

- En el PDF del historial, una corrección con textos muy largos se salía de la hoja y perdía el final. Tampoco quedan ya
  títulos ni líneas sueltas al pie de una página.
- El aviso de demasiados intentos dice cuánto falta de verdad. Antes repetía siempre la espera completa.
- El recuadro del sistema carga su letra (VT323) al abrir la app, también con la API caída, y no aparece con otra.
- En los formularios por pasos, el segundo toque de un toque doble caía en el botón que aparecía en ese lugar: en el
  celular devolvía al paso anterior o cancelaba, y con Enter llenaba de errores un paso recién abierto. Ahora los
  botones esperan medio segundo después de cambiar de paso.
- `GET /api/equipos?estado=de_baja` y los demás valores documentados con guion bajo respondían 400.
- Con un enlace de invitación incompleto abierto, pegar el completo en la misma pestaña funciona sin recargar.
- Un cliente ya no puede dar de baja un equipo con un servicio abierto: la API responde 409 y la app le dice que hable con
  el técnico. El técnico sí puede, y termina el servicio desde la ficha del equipo de baja.

## [0.4.0-beta.1] - 2026-12-20

Fase 4 de 8: vistas y PDF (en curso). Primera versión de prueba con el trabajo del técnico en la app; faltan las
correcciones, la administración de empresas y usuarios, y el cierre de la fase.

### Cambios incompatibles

- El refresh token ya no viaja en el cuerpo: `POST /api/auth/login` lo entrega en la cookie `vitae_sesion` (HttpOnly,
  Secure, SameSite=Strict, ruta `/api/auth`) y su respuesta deja de traer `refreshToken`. `POST /api/auth/refresh` no
  lleva cuerpo: lee la cookie y la reemplaza por una nueva. Si la sesión no es válida responde 401 y borra la cookie.

### Agregado

- `POST /api/auth/logout`: revoca el refresh token de la cookie y la borra. Responde 204 aunque no haya sesión. El token
  de acceso sigue valiendo hasta que vence (15 minutos).
- CORS solo para el origen de `App:UrlFrontend`, con credenciales. Expone `Content-Disposition`, `Location` y
  `Retry-After`.
- https en la red local para probar desde un celular: `scripts/certificado-local.mjs` (certificado de desarrollo con
  mkcert), `docker-compose.red-local.yml` y la guía `docs/probar-desde-el-celular.md`.
- `GET /api/equipos/{id}/historial.pdf`: el historial del equipo en PDF (identificación, ficha técnica y línea de vida
  completa), con las fechas en hora de Colombia y un enlace a la ficha en la app.
- `GET /api/servicios/{id}/orden.pdf`: la orden de servicio para imprimir y firmar, con el N.º en rojo, el sello EN
  REVISIÓN o ENTREGADO, lo registrado en cada etapa y dos espacios de firma. Por defecto trae la copia del cliente; con
  `?copias=todas`, también la del técnico y la de archivo, en papel blanco y con una franja de color cada una.
- Los dos PDF los descargan el admin y el cliente. Nunca llevan la parte interna, ni "asignado a", ni nombres de personas.
  Nuevo grupo "Informes" en Swagger.
- La orden de servicio identifica a las dos partes: arriba el técnico (nombre comercial, teléfono, correo y NIT/RUT
  opcional) y el nombre de la empresa o persona natural cliente. Los datos del técnico se configuran con las variables
  `App__Tecnico__*`; fuera de Development son obligatorios y la API no arranca sin ellos.
- Frontend en `web/` (React, TypeScript, Vite, Tailwind CSS 4 y React Router), con su propio trabajo en la CI (lint,
  pruebas y build). Por ahora trae:
  - inicio de sesión que, al entrar, vuelve a la página pedida (por ejemplo, la del QR de un equipo);
  - la página para crear la contraseña con un enlace de invitación;
  - cierre de sesión;
  - tema oscuro (el de siempre) y claro;
  - las pantallas del sistema en el recuadro de arranque: carga, sin conexión (también si la API está caída), error del
    sistema y página que no existe.
- La sesión del frontend guarda el token de acceso solo en memoria y la recupera al recargar con la cookie. Nunca
  manda dos renovaciones a la vez, ni desde dos pestañas, porque la API revoca todas las sesiones si recibe dos veces
  el mismo refresh.
- `npm run dev:red` sirve el frontend por https en la red local con el certificado de mkcert, para probar desde un
  celular.
- `GET /api/equipos?buscar=`: filtra la lista por una parte del código VT, sin distinguir mayúsculas (hasta 100
  caracteres). No amplía lo visible: el filtro de empresa sigue aplicándose.
- Consulta en el frontend:
  - lista de equipos por páginas, con búsqueda por código; la página y la búsqueda quedan en la URL;
  - ficha del equipo en `/equipos/{código}`, la ruta que abre el QR: etiqueta de activo, foto, datos, ficha técnica y
    línea de vida con todos los eventos. Solo el servicio en curso despliega sus etapas; los entregados las muestran,
    con sus evidencias, si se piden;
  - evidencias, foto y etiqueta descargadas con el token y mostradas con URL `blob:` que se liberan al salir; nunca se
    abren con la URL de la API;
  - botón para descargar el PDF del historial, con el nombre que pone la API.
- Trabajo del técnico y del cliente en el frontend:
  - alta de un equipo con su ficha técnica en tres pasos (identificación, ficha técnica y más datos). El técnico lo
    deja activo y puede abrir su primer servicio; el cliente lo deja pendiente (RF-07);
  - "Por revisar" en el menú del técnico, con los equipos pendientes, para confirmarlos (abre su primer servicio) o
    rechazarlos con motivo;
  - desde la ficha: abrir un servicio y registrar la etapa siguiente, cada una en su página: Diagnóstico, Tratamiento
    con sus cambios de componente (que pueden actualizar la ficha) y "Registrar entrega";
  - evidencias (foto, captura o resultado de herramienta) y la foto del equipo, con vista previa y el límite de 10 MB
    comprobado antes de subir;
  - parte interna (notas, precio y minutos) solo para el técnico, en un recuadro "Solo la ves tú" en cada servicio,
    con sus versiones y el motivo de cada cambio. Si alguien guardó antes, lo dice sin perder lo escrito;
  - imprimir la orden de servicio en una pestaña nueva (copia del cliente, o las tres copias para el técnico); sin
    visor de PDF, como en Chrome para Android, se descarga;
  - dar de baja con motivo, para los dos roles;
  - lo que se escribe en un formulario se guarda en la pestaña (`sessionStorage`), por persona, hasta enviarlo o
    cerrar sesión. Los errores de la API quedan junto a su campo.

### Cambiado

- Los mensajes de validación de la API salen en español ("Este dato es obligatorio.", "Debe tener entre 5 y 500
  caracteres.") y el título de un 400 es "Los datos no son válidos.". Los mensajes propios de cada campo no cambian.

## [0.3.0] - 2026-12-20

Fase 3 de 8: historial. Solo backend. Trae tres migraciones nuevas, que en Development se aplican al arrancar.

### Cambios incompatibles

- `POST /api/equipos/{id}/confirmacion` exige un cuerpo con `loQueBuscaCliente` (de 5 a 4000 caracteres): confirmar un
  equipo abre su primer servicio, en Ingreso.
- Se elimina `GET /api/equipos/{id}/eventos`; lo reemplaza `GET /api/equipos/{id}/historial`, que es paginado.

### Agregado

- Servicios por etapas (Ingreso, Diagnóstico, Tratamiento y Entrega): `POST /api/equipos/{id}/servicios`,
  `GET /api/servicios/{id}` y `POST /api/servicios/{id}/etapas`, solo el admin registra. Cada servicio recibe un
  número de orden consecutivo; las etapas van en orden, una vez cada una, y sus fechas no retroceden ni van al futuro.
  Un servicio ya terminado se puede registrar completo en una sola petición.
- Como máximo un servicio abierto por equipo, y solo en equipos activos. PostgreSQL revisa también las reglas de las
  etapas: dos peticiones a la vez no dejan dos servicios abiertos ni la misma etapa dos veces (la segunda recibe 409).
- Cambios de componente y de software en el Tratamiento: cada uno queda como evento de la línea de vida y, si toca un
  campo de la ficha, la ficha se actualiza. Pueden indicar el equipo de origen o de destino de la pieza, siempre de la
  misma empresa.
- `GET /api/equipos/{id}/historial`: la línea de vida paginada, del evento más antiguo al más reciente, con el detalle
  de cada servicio, cambio y corrección. Es la misma respuesta para el admin y para el cliente.
- El admin puede abrir el primer servicio en el alta de un equipo enviando `loQueBuscaCliente`. El cliente no envía
  ese campo (400): lo registra el técnico al confirmar.
- Parte interna de cada evento, solo para el admin: notas, precio en pesos colombianos (entero) y minutos invertidos.
  `POST /api/eventos/{id}/interno` guarda una versión nueva y conserva la anterior; desde la segunda pide el motivo
  del cambio y la versión que se estaba viendo (si alguien guardó otra entre tanto, 409).
  `GET /api/eventos/{id}/interno` da todas las versiones y `GET /api/equipos/{id}/interno`, la vigente de cada evento.
  El cliente nunca la recibe, por ninguna ruta.
- Correcciones: `POST /api/equipos/{id}/correcciones` corrige el texto o la fecha de una etapa, un cambio de componente
  o la identificación y la ficha del equipo, siempre con motivo. Lo corregido no se edita: la corrección guarda la versión
  anterior y la nueva de los campos que cambian, y el historial muestra la versión vigente marcada con `corregida` en
  las etapas y `corregido` en los cambios. El cliente ve el motivo y la versión anterior. Si dos correcciones del mismo
  equipo llegan a la vez, la segunda recibe 409.
- Una fecha de etapa corregida no puede ser futura ni romper el orden de las etapas, y la línea de vida se ordena por la
  fecha vigente.
- El cambio de "asignado a" en una corrección queda en `datosPersonales`, aparte de las versiones, para que la Fase 5
  pueda anonimizarlo.
- Evidencias de un servicio: `POST /api/servicios/{id}/evidencias` (solo admin, multipart) recibe fotos y capturas en
  JPEG, PNG o WebP, y resultados de herramientas en PDF o texto. El tipo se valida por el contenido, no por la
  extensión. Las imágenes se vuelven a codificar sin metadatos (se pierde el GPS), derechas según su orientación y con
  máximo 2048 px por lado; el texto se guarda comprimido. Hasta 10 MB por archivo (413), 40 megapíxeles por imagen (413)
  y 20 evidencias por servicio (409). El detalle de cada servicio lista sus evidencias.
- `GET /api/evidencias/{id}/contenido` entrega el archivo, a los dos roles, con cabeceras que impiden que el navegador
  lo interprete como página. Una evidencia de otra empresa responde 404.
- Pruebas que protegen el historial: una recorre todas las rutas de la API con la sesión de un cliente y falla si
  alguna deja ver la parte interna; otra comprueba de punta a punta, por HTTP, que el cliente lee los cinco eventos de
  un equipo (alta, servicio, cambio de componente, corrección y baja) en orden y sin campos internos.
- Foto del equipo: `POST /api/equipos/{id}/foto` (solo admin) la guarda como una corrección de la ficha y conserva la
  anterior; `GET /api/equipos/{id}/foto` la entrega. Los equipos indican `tieneFoto`.

### Cambiado

- La versión anterior que guarda una confirmación ya no incluye "asignado a": es un dato personal y las versiones del
  historial no se pueden borrar (Ley 1581). La migración lo quita también de las confirmaciones ya guardadas.

### Dependencias

- SkiaSharp 4.159.0 y SkiaSharp.NativeAssets.Linux.NoDependencies 4.159.0 (MIT), para las imágenes.

## [0.2.0] - 2026-12-19

Fase 2 de 8: inventario. Solo backend. El MVP son las fases 1 a 6; la 7 (Power BI) y la 8 (n8n) son extensiones.

### Cambios incompatibles

- Se eliminan `PUT /api/equipos/{id}` y `DELETE /api/equipos/{id}`. El estado de un equipo solo cambia con eventos
  (confirmación, rechazo, baja) y ningún equipo se borra.
- El alta de equipos ya no recibe `estado`: lo que registra el admin entra activo y lo que registra el cliente,
  pendiente. Una empresa inexistente o ajena en el alta responde 404.
- `GET /api/equipos`, `/api/empresas` y `/api/usuarios` responden `{elementos, pagina, tamano, total}` en lugar de un
  arreglo, con `?pagina` (desde 1) y `?tamano` (20 por defecto, máximo 100).
- Nueva variable obligatoria fuera de Development: `App__UrlFrontend`, la dirección pública del frontend. En
  Production la API no arranca si falta o apunta a `localhost`.

### Agregado

- Ficha técnica de cada equipo, tipo de equipo y código interno para los que no tienen serial. Rechazo de valores que
  parecen claves de licencia o contraseñas.
- Alta de equipos por el cliente, que quedan pendientes; `POST /api/equipos/{id}/confirmacion` (exige la ficha completa
  y permite corregir los datos), `/rechazo` y `/baja`, con motivo. Estado nuevo `rechazado`.
- Línea de vida del equipo: eventos de alta, confirmación, rechazo y baja con fecha, autor y rol
  (`GET /api/equipos/{id}/eventos`). La confirmación guarda la versión anterior de los datos.
- Protección en PostgreSQL: los eventos no se editan ni se borran, y los equipos y sus fichas no se borran.
- Control de concurrencia: si el equipo cambió al mismo tiempo, la confirmación, el rechazo o la baja responden 409.
- Invitaciones de un solo uso para que el cliente cree su contraseña (`POST /api/usuarios/{id}/invitacion` y
  `POST /api/invitaciones/aceptar`). Vencen en 72 horas y un enlace nuevo anula el anterior. Un usuario puede crearse
  sin contraseña.
- Límite de intentos con respuesta 429 y `Retry-After`: login por correo + IP y por IP, renovación de sesión y
  aceptación de invitaciones. Cupos configurables en `LimiteIntentos`.
- Etiqueta de activo en SVG con QR (`GET /api/equipos/{id}/etiqueta`) y búsqueda por código
  (`GET /api/equipos/codigo/{codigo}`). La etiqueta solo lleva el código VT, el serial o código interno y la dirección
  de la ficha.
- Filtro `?estado=` en el listado de equipos.
- Migraciones que completan los datos existentes: cada equipo recibe su evento de alta.
- Banner del README con el mapa de 8 fases.

## [0.1.0] - 2026-12-15

Fase 1 de 6: autenticación, roles y aislamiento entre empresas. Solo backend.

### Agregado

- Inicio de sesión con JWT (`POST /api/auth/login`), renovación con refresh token rotativo (`POST /api/auth/refresh`)
  y datos del usuario actual (`GET /api/auth/me`).
- Detección de reuso del refresh token: si se presenta uno ya rotado, se revocan todas las sesiones del usuario.
- Mismo 401 y mismo mensaje para correo inexistente, clave incorrecta o cuenta inactiva.
- Roles admin y cliente. Cada petición comprueba que el usuario siga activo y con el mismo rol.
- Aislamiento entre empresas con filtros globales de EF Core; un recurso de otra empresa responde 404.
- Administración de empresas, usuarios, membresías y equipos (solo admin); consulta de equipos para clientes.
- Borrado lógico: eliminar una empresa o un usuario lo desactiva.
- Base de datos PostgreSQL 17 en snake_case, con enums guardados como texto y migraciones de EF Core.
- Datos ficticios de desarrollo.
- Swagger en español con autorización JWT, ejemplos y la identidad visual de Vitae Tech en tema claro y oscuro.
- Pruebas de integración con PostgreSQL real (Testcontainers), incluidas las de aislamiento.
- Docker Compose con la API y PostgreSQL; `.env.example` con las variables necesarias.
- Integración continua en GitHub Actions: compilación, formato y pruebas.
- README con el banner de progreso por fases y su generador (`docs/banner/generar.js`).
- Registro de decisiones en `docs/decisiones.md`.

[Sin publicar]: https://github.com/Sergio-Velandia/Vitae-Tech/compare/v0.5.0...HEAD
[0.5.0]: https://github.com/Sergio-Velandia/Vitae-Tech/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/Sergio-Velandia/Vitae-Tech/compare/v0.4.0-beta.1...v0.4.0
[0.4.0-beta.1]: https://github.com/Sergio-Velandia/Vitae-Tech/compare/v0.3.0...v0.4.0-beta.1
[0.3.0]: https://github.com/Sergio-Velandia/Vitae-Tech/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/Sergio-Velandia/Vitae-Tech/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/Sergio-Velandia/Vitae-Tech/releases/tag/v0.1.0
