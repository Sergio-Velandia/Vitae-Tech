# Guía de estudio de Vitae Tech

Para explicar el proyecto en una entrevista o en la sustentación. Describe la versión 0.5.0 y cada afirmación está
comprobada contra el código.

**Cómo estudiarla.** Lee un tema, abre los archivos que nombra y responde las tres preguntas en voz alta antes de leer
la respuesta. Si no puedes señalar la línea que respalda lo que dices, vuelve al archivo.

**El proyecto en 30 segundos.** Vitae Tech es la hoja de vida digital de los equipos de cómputo que atiende un técnico
independiente. El técnico (rol `admin`) registra lo que le hace a cada equipo y sus clientes lo consultan, cada uno solo
lo de sus empresas. Lo registrado no se edita ni se borra: un error se arregla con una corrección que queda a la vista.
El backend es una API en .NET 10 con PostgreSQL 17 y el frontend, una app en React con TypeScript.

1. [Recorrido de una petición](#1-recorrido-de-una-petición-de-react-a-postgresql)
2. [REST y códigos de estado](#2-rest-y-códigos-de-estado)
3. [JWT, refresh rotativo y cookie HttpOnly](#3-jwt-refresh-rotativo-y-cookie-httponly)
4. [Roles, filtro por empresa y 404](#4-roles-filtro-por-empresa-y-por-qué-404-y-no-403)
5. [EF Core y migraciones](#5-ef-core-y-migraciones)
6. [Triggers e historial que no se borra](#6-triggers-e-historial-que-no-se-borra)
7. [Concurrencia y 409](#7-concurrencia-y-409)
8. [Pruebas con Testcontainers y sabotajes](#8-pruebas-con-testcontainers-y-sabotajes)
9. [Docker y CI](#9-docker-y-ci)
10. [CORS, HTTPS, certificados y mkcert](#10-cors-https-certificados-y-mkcert)
11. [Una demo que borra su base sin poner en riesgo la real](#11-una-demo-que-borra-su-base-sin-poner-en-riesgo-la-real)

---

## 1. Recorrido de una petición, de React a PostgreSQL

### Qué es

El camino que sigue un dato desde que alguien abre una pantalla hasta que la base responde, y su regreso. El ejemplo es
abrir la ficha de un equipo, `/equipos/VT-TREB0001`, la página a la que lleva el QR.

1. **La página pide.** `PaginaFichaEquipo` llama a `useConsulta`, que lanza la petición al aparecer la página y la
   cancela si la persona se va.
2. **El cliente pone la credencial.** `pedir` revisa el token de acceso. Si no hay o le quedan menos de 30 segundos, lo
   renueva primero. Luego envía la petición con la cabecera `Authorization: Bearer …`.
3. **Vite la reenvía** (solo en desarrollo). El navegador habla con `localhost:5173` y Vite pasa todo lo de `/api` a la
   API en `localhost:8080`.
4. **La API la hace pasar por una fila de filtros**, los *middlewares*, en este orden: cabeceras de seguridad, manejo de
   errores, CORS, límite de intentos, autenticación (¿quién eres?) y autorización (¿puedes?).
5. **Llega al controlador.** La ruta `GET /api/equipos/codigo/{codigo}` ejecuta `ObtenerPorCodigo`, que solo dice "busca
   el equipo con este código".
6. **EF Core escribe el SQL** y le suma por su cuenta el filtro de la empresa. Npgsql, el conector, lo envía a PostgreSQL.
7. **Vuelve la respuesta.** Las filas se convierten en un `EquipoDto`, el DTO en JSON, y React vuelve a pintar la página
   con los datos. Si no hay equipo, la API responde 404 y la página dice "Equipo no encontrado".

### Por qué lo usamos

Cada capa tiene una sola tarea: React pinta, el cliente de la API maneja la sesión, el controlador decide y la base
guarda. Así, una regla vive en un solo lugar. Por ejemplo, ninguna página sabe renovar un token.

### En qué archivo está

| Paso | Archivo |
|---|---|
| Página y consulta | [FichaEquipo.tsx](../web/src/paginas/FichaEquipo.tsx) y [useConsulta.ts](../web/src/utilidades/useConsulta.ts) |
| Cliente de la API | [cliente.ts](../web/src/api/cliente.ts): `pedir`, `conSesion` y `conToken` |
| Reenvío de Vite | [vite.config.js](../web/vite.config.js) |
| Orden de los middlewares | [Program.cs](../src/VitaeTech.Api/Program.cs) |
| Controlador | [EquiposController.cs](../src/VitaeTech.Api/Inventario/EquiposController.cs): `ObtenerPorCodigo`, y [LectorEquipos.cs](../src/VitaeTech.Api/Inventario/LectorEquipos.cs): `Proyectar` |
| Filtro por empresa | [VitaeDbContext.cs](../src/VitaeTech.Api/Datos/VitaeDbContext.cs) |

### Qué pasaría sin eso

Si cada página hiciera su propio `fetch`, cada una tendría que renovar el token y traducir los errores. Bastaría con que
una lo hiciera distinto para que la sesión se cerrara sola: dos renovaciones a la vez son un riesgo real (tema 3). Y si
la autorización fuera antes que la autenticación, la API intentaría dar permisos sin saber a quién.

### Preguntas de entrevista

**1. ¿Qué es un middleware y por qué importa el orden?**
Es una pieza por la que pasa cada petición antes de llegar al controlador, y la respuesta al volver. Puede dejarla
seguir o responder ella misma. El orden importa porque cada una depende de la anterior: `UseAuthentication` identifica a
la persona y `UseAuthorization` usa esa identidad. CORS va antes de las dos porque el navegador manda una petición de
comprobación, `OPTIONS`, que no lleva token.

**2. ¿Por qué la API devuelve un `EquipoDto` y no la entidad `Equipo`?**
Un DTO es un objeto hecho para viajar. Devuelve solo los campos que elegí, así que una columna nueva en la base no
aparece sola en la respuesta. También evita ciclos (un equipo tiene eventos y cada evento tiene su equipo) y permite que
EF pida a la base solo las columnas necesarias.

**3. ¿Qué pasa si la persona cambia de página antes de que llegue la respuesta?**
`useConsulta` usa un `AbortController`: al salir de la página cancela la petición. Además guarda a qué ruta pertenece
cada resultado, así que una respuesta atrasada no se pinta en la página equivocada.

---

## 2. REST y códigos de estado

### Qué es

REST es una forma de ordenar una API: la URL nombra una cosa (`/api/equipos/{id}`) y el verbo HTTP dice qué hacer con
ella (`GET` leer, `POST` crear o ejecutar una acción, `PUT` reemplazar, `DELETE` quitar). El código de estado es un número
que resume qué pasó, para que el programa que llama decida sin leer el texto.

| Código | Qué significa | Ejemplo en Vitae Tech |
|---|---|---|
| 200 | Bien, aquí está | Leer un equipo; registrar la etapa siguiente |
| 201 | Creado | Abrir un servicio; la cabecera `Location` dice dónde quedó |
| 204 | Bien, sin contenido | Cerrar sesión |
| 400 | Los datos no son válidos | Un motivo vacío, con el error de cada campo |
| 401 | No sé quién eres | Sin token o con uno vencido |
| 403 | Sé quién eres y no puedes hacer esto | Un cliente intenta confirmar un equipo |
| 404 | No existe para ti | Un código inventado o un equipo de otra empresa |
| 409 | Choca con el estado actual | Abrir un servicio cuando ya hay uno abierto |
| 429 | Demasiados intentos | El sexto inicio de sesión en un minuto con el mismo correo, desde la misma conexión |

### Por qué lo usamos

Son reglas que cualquier programador y cualquier navegador ya conocen. Los errores llevan además un cuerpo estándar,
*ProblemDetails*, con título y detalle en español, que la app puede mostrar.

### En qué archivo está

- [HistorialController.cs](../src/VitaeTech.Api/Historial/HistorialController.cs): `AbrirServicio` reúne 201, 400, 404 y 409.
- [Program.cs](../src/VitaeTech.Api/Program.cs): `AddProblemDetails`, y [MensajesEnEspanol.cs](../src/VitaeTech.Api/Validacion/MensajesEnEspanol.cs), que traduce los mensajes.
- [LimiteIntentos.cs](../src/VitaeTech.Api/Autenticacion/LimiteIntentos.cs): el 429 y su cabecera `Retry-After`.
- [cliente.ts](../web/src/api/cliente.ts): `errorDe` convierte cada código en un tipo de error de la app.

### Qué pasaría sin eso

Si la API respondiera siempre 200 con un texto de error adentro, la app no sabría si pedir la sesión otra vez (401),
mostrar "no encontrado" (404) o avisar que alguien se adelantó (409). Tendría que adivinarlo leyendo el mensaje.

### Preguntas de entrevista

**1. ¿Cuál es la diferencia entre 401 y 403?**
401 es "no sé quién eres": falta el token, venció o no es válido, y se arregla iniciando sesión. 403 es "sé quién eres,
pero tu rol no puede hacer esto", y volver a entrar no cambia nada. En mi API, 403 aparece cuando un cliente llama a una
ruta que es solo del técnico.

**2. ¿Cuándo respondes 400 y cuándo 409?**
400 si la petición está mal por sí misma: le falta un dato o tiene una fecha futura. 409 si está bien escrita, pero choca
con el estado actual: registrar el Tratamiento cuando el servicio sigue en Ingreso. El 400 se corrige cambiando los
datos; el 409, volviendo a cargar y mirando en qué va.

**3. ¿Por qué dar de baja un equipo es un `POST` a `/baja` y no un `DELETE`?**
Porque no se borra nada. La baja cambia el estado, exige un motivo y agrega un evento al historial. `DELETE` daría a
entender que el equipo desaparece. De hecho, `/api/equipos` no tiene ningún `DELETE` y hay una prueba que lo vigila:
`La_api_no_ofrece_ninguna_forma_de_borrar_un_equipo`.

---

## 3. JWT, refresh rotativo y cookie HttpOnly

### Qué es

HTTP no recuerda quién eres entre una petición y otra. Hay que mostrar una credencial cada vez, y aquí son dos:

- **Token de acceso (JWT).** Como una manilla de evento: dice quién eres y qué rol tienes, y lleva una firma que solo el
  servidor puede hacer. Dura 15 minutos. No está cifrado: cualquiera que lo tenga puede leerlo, pero no cambiarlo sin
  romper la firma.
- **Refresh token.** Como el tiquete para pedir otra manilla. Son 64 bytes al azar, dura 7 días y solo sirve en
  `/api/auth`. Es **rotativo**: cada vez que se usa se cambia por uno nuevo y el anterior queda gastado.

El token de acceso vive en una variable de JavaScript. El refresh viaja en la cookie `vitae_sesion`, con cuatro
protecciones: `HttpOnly` (el JavaScript de la página no puede leerla), `Secure` (solo por https), `SameSite=Strict` (otro
sitio no puede hacer que el navegador la envíe) y `Path=/api/auth` (no viaja con el resto de peticiones).

### Por qué lo usamos

El token corto limita el daño si alguien lo roba, y el refresh evita pedir la contraseña cada 15 minutos. La rotación
permite **detectar un robo**: si alguien presenta un refresh que ya se cambió hace más de 10 segundos, hay dos personas
con la misma credencial. La API cierra entonces todas las sesiones de ese usuario.

Los 10 segundos de margen existen por la mala señal. Si la respuesta de una renovación se pierde, el navegador repite con
el token viejo. Dentro del margen, la API devuelve el mismo sucesor en lugar de tratarlo como robo.

### En qué archivo está

- [ServicioTokens.cs](../src/VitaeTech.Api/Autenticacion/ServicioTokens.cs): crea el JWT y el refresh. En la base solo se guarda el hash SHA-256 del refresh.
- [ServicioAutenticacion.cs](../src/VitaeTech.Api/Autenticacion/ServicioAutenticacion.cs): inicio de sesión, `RenovarAsync`, `CanjearAsync` y `MargenReintento`.
- [ConfiguracionAutenticacion.cs](../src/VitaeTech.Api/Autenticacion/ConfiguracionAutenticacion.cs): cómo se valida cada token.
- [CookieSesion.cs](../src/VitaeTech.Api/Autenticacion/CookieSesion.cs): la cookie y sus protecciones.
- [cliente.ts](../web/src/api/cliente.ts): `renovarSesion`, que nunca deja dos renovaciones a la vez, ni entre pestañas (Web Locks).
- [AutenticacionTests.cs](../tests/VitaeTech.Api.Tests/AutenticacionTests.cs) y [CookieSesionTests.cs](../tests/VitaeTech.Api.Tests/CookieSesionTests.cs).

### Qué pasaría sin eso

Con un solo token de larga duración en `localStorage`, un script malicioso que entrara en la página (XSS) podría
copiarlo y usarlo durante días desde otro computador. Sin rotación, un refresh robado serviría 7 días sin que nadie lo
notara.

### Preguntas de entrevista

**1. Un JWT no se puede anular. ¿Qué pasa si desactivas a un usuario que tiene uno vigente?**
En muchos sistemas seguiría entrando hasta que venza. En el mío no: en cada petición, `ValidarUsuarioVigenteAsync`
consulta que el usuario siga activo y con el mismo rol. Cuesta una consulta pequeña por petición y a cambio el corte es
inmediato. Lo prueba `Desactivar_al_usuario_invalida_su_token_vigente`. Lo que sí queda es que cerrar sesión anula el
refresh, pero no el token de acceso que ya existía, que muere solo en un máximo de 15 minutos.

**2. ¿La cookie HttpOnly te protege por completo de un XSS?**
No. Impide que el script se **lleve** el refresh, pero mientras la página esté abierta podría hacer peticiones en nombre
de la persona. Por eso es una capa y no la única. Falta la CSP de la app, que limita qué scripts se ejecutan: está
anotada para la Fase 6.

**3. ¿Por qué guardas el refresh con un hash y por qué SHA-256 y no el mismo de las contraseñas?**
Con el hash, quien lea la base no obtiene sesiones que pueda usar. Las contraseñas necesitan un hash lento y con sal
porque la gente elige claves fáciles de adivinar; para eso uso el `PasswordHasher` de ASP.NET Core. El refresh son 64
bytes al azar: no hay nada que adivinar, así que basta un hash rápido.

---

## 4. Roles, filtro por empresa y por qué 404 y no 403

### Qué es

Son dos preguntas distintas:

- **¿Qué puedes hacer?** Lo decide el rol. Hay dos: `admin` (el técnico) y `cliente`. Las rutas del técnico llevan
  `[Authorize(Policy = Politicas.SoloAdmin)]`.
- **¿Qué puedes ver?** Lo decide la empresa. Un cliente ve los equipos de las empresas activas donde tiene una
  *membresía*. El técnico ve todo.

La segunda se resuelve con los **filtros globales** de EF Core: una condición escrita una sola vez que EF agrega a todas
las consultas de una tabla. Quien escribe `db.Equipos` ya recibe solo lo permitido.

El filtro depende de un *alcance* con tres valores: `Ninguno`, `Empresas` y `Total`. El valor por defecto es `Ninguno`:
si algo falla al identificar a la persona, no ve nada.

El historial tiene una condición más. Cada evento guarda la empresa que tenía el equipo cuando pasó, y un cliente lo ve solo
si es de su empresa y esa empresa sigue teniendo el equipo. Así, si un equipo se traslada a otra empresa, la nueva no lee lo
anterior. De dónde vino y por qué se guarda en una tabla aparte, `traslado_reservado`, que solo ve el técnico.

**Por qué 404.** Si un cliente pide un equipo de otra empresa, la API responde lo mismo que si no existiera. Un 403
diría "existe, pero no es tuyo", y con eso se podría averiguar qué códigos son reales.

### Por qué lo usamos

Varias empresas comparten la misma base. El error más grave sería mostrarle a una los datos de otra, y el más fácil de
cometer es olvidar un `Where` en un controlador nuevo. Con el filtro global no hay nada que recordar.

### En qué archivo está

- [VitaeDbContext.cs](../src/VitaeTech.Api/Datos/VitaeDbContext.cs): los `HasQueryFilter`, uno por tabla.
- [AlcanceDatos.cs](../src/VitaeTech.Api/Acceso/AlcanceDatos.cs) y [ContextoUsuarioHttp.cs](../src/VitaeTech.Api/Acceso/ContextoUsuarioHttp.cs): el único lugar que decide que el admin ve todo.
- [ConfiguracionAutenticacion.cs](../src/VitaeTech.Api/Autenticacion/ConfiguracionAutenticacion.cs): la política `SoloAdmin` y la regla de que toda ruta exige sesión salvo las marcadas.
- [AislamientoTests.cs](../tests/VitaeTech.Api.Tests/AislamientoTests.cs), [AutorizacionTests.cs](../tests/VitaeTech.Api.Tests/AutorizacionTests.cs) y [RecorridoDeRutasTests.cs](../tests/VitaeTech.Api.Tests/RecorridoDeRutasTests.cs).

### Qué pasaría sin eso

Cada controlador tendría que filtrar a mano, y uno solo que lo olvidara dejaría ver equipos ajenos sin dar ningún error.
Es una de las fallas más comunes en las API: cambiar el id de la URL y ver lo de otro (se conoce como IDOR).

### Preguntas de entrevista

**1. Si el rol viene dentro del token, ¿por qué no guardas también ahí las empresas?**
Porque el token vive 15 minutos y quedaría desactualizado. La membresía se consulta en la base en cada petición, así que
quitarla corta el acceso de inmediato. Lo prueba `Quitar_una_membresia_corta_el_acceso_de_inmediato`.

**2. Entonces, ¿cuándo respondes 403?**
Cuando la **acción** está prohibida para el rol, sin importar el equipo: un cliente recibe 403 al intentar confirmar
incluso uno suyo. Eso no revela nada, porque la regla es la misma para todos. El 404 es para un **recurso** que la persona
no puede ver.

**3. ¿Cómo aseguras que una ruta nueva no filtre las notas internas ni el precio?**
Con dos defensas. El filtro de `EventoInterno` solo deja pasar el alcance `Total`, así que un cliente no recibe ninguna
fila. Y `RecorridoDeRutasTests` lista todas las rutas registradas, llama a cada una como cliente y busca valores
centinela que solo están en la parte interna. Si alguien agrega una ruta y no la incluye, la prueba falla.

---

## 5. EF Core y migraciones

### Qué es

**EF Core** es un traductor entre objetos de C# y tablas (un ORM). Escribo
`db.Equipos.Where(e => e.CodigoQr == codigo)` y él genera el SQL. Al cambiar un objeto y llamar a `SaveChangesAsync`,
calcula qué cambió y lo guarda todo en una transacción: o entra completo o no entra nada.

Una **migración** es un archivo con un paso del cambio de la base: crear una tabla, agregar una columna. Es como un
historial de Git, pero de la estructura. La tabla `__EFMigrationsHistory` anota cuáles ya se aplicaron. El proyecto tiene
13, desde `Inicial` hasta `Traslado`.

### Por qué lo usamos

El compilador revisa las consultas, los valores viajan como parámetros (lo que evita la inyección SQL) y cualquiera
puede crear la misma base desde cero con las migraciones. Cuando EF no alcanza, uso SQL escrito a mano: los triggers del
tema 6 están dentro de las migraciones con `migrationBuilder.Sql`.

### En qué archivo está

- [VitaeDbContext.cs](../src/VitaeTech.Api/Datos/VitaeDbContext.cs): las tablas y los filtros.
- [Configuraciones/](../src/VitaeTech.Api/Datos/Configuraciones/): longitudes, índices, llaves y reglas `CHECK` de cada tabla.
- [Migraciones/](../src/VitaeTech.Api/Datos/Migraciones/): los 13 pasos y la foto actual del modelo.
- [ConfiguracionDatos.cs](../src/VitaeTech.Api/Datos/ConfiguracionDatos.cs): la conexión, los nombres en snake_case y cuándo se aplican las migraciones.

### Qué pasaría sin eso

Sin migraciones, cada cambio sería un script suelto que alguien tendría que recordar ejecutar, y la base de un compañero
terminaría distinta de la mía. Sin EF, escribiría a mano cada consulta y cada conversión de fila a objeto, y el filtro
por empresa habría que repetirlo en todas.

### Preguntas de entrevista

**1. ¿Qué es el problema N+1 y cómo lo evitas?**
Es pedir una lista y después hacer una consulta más por cada fila: 100 equipos, 101 consultas. Lo evito trayendo los
datos relacionados juntos. En la lista de equipos, `ConUltimoServicioAsync` busca el último servicio de todos los de la
página con una sola consulta. Una prueba cuenta los comandos SQL:
`La_lista_hace_las_mismas_consultas_con_uno_que_con_muchos_equipos`.

**2. ¿Qué hace `AsNoTracking`?**
EF guarda una copia de lo que lee para detectar cambios después. Si solo voy a mostrar el dato, esa copia sobra, y
`AsNoTracking` la evita. Al modificar un equipo no lo uso, porque justamente necesito que EF detecte qué cambió.

**3. ¿Aplicas las migraciones al arrancar la API?**
Solo en desarrollo y en las pruebas. `BaseDatos:AplicarMigraciones` está en `false` por defecto, porque en producción
conviene aplicarlas como un paso aparte y revisado: si una falla, no quiero que tumbe el servicio. Cómo se hará al
publicar se define en la Fase 6. Un detalle útil: si cambio el modelo y olvido crear la migración, EF se niega a migrar y
la API no arranca en desarrollo ni en las pruebas, así que el olvido se nota de una vez.

---

## 6. Triggers e historial que no se borra

### Qué es

Un **trigger** es una función que vive en la base y se ejecuta sola cuando alguien inserta, cambia o borra una fila. Los
de Vitae Tech hacen dos trabajos:

- **Impedir.** Antes de un `UPDATE` o un `DELETE` en el historial, `vitae_rechazar_cambio` lanza un error y la operación
  se cancela.
- **Validar.** `vitae_validar_servicio` revisa que las etapas vayan en orden (Ingreso, Diagnóstico, Tratamiento, Entrega),
  que las fechas no retrocedan y que haya como máximo un servicio abierto por equipo.

| Tabla | ¿Se puede cambiar? | ¿Se puede borrar? |
|---|---|---|
| `evento`, `servicio`, `etapa_servicio`, `cambio_componente`, `correccion`, `correccion_dato_personal`, `evento_interno`, `evidencia`, `adjunto` | No, salvo borrar un dato personal (pregunta 3) | No |
| `equipo`, `ficha_tecnica` | Sí, porque muestran el estado actual | No |

Si el técnico se equivoca, registra una **corrección** con su motivo. El original queda intacto, la corrección guarda la
versión anterior y la nueva, y la app muestra la vigente marcada como corregida.

### Por qué lo usamos

Una hoja de vida solo vale si se puede confiar en ella. El cliente debe saber que nadie cambió en silencio lo que se hizo
hace un año. La regla está en la base, y no solo en la API, para que también la respete quien entre directo con un
programa de SQL.

### En qué archivo está

- [20261216020554_Eventos.cs](../src/VitaeTech.Api/Datos/Migraciones/20261216020554_Eventos.cs): `vitae_rechazar_cambio` y los primeros triggers.
- [20261219235358_Historial.cs](../src/VitaeTech.Api/Datos/Migraciones/20261219235358_Historial.cs): los del resto del historial y `vitae_validar_servicio`.
- [CorreccionesController.cs](../src/VitaeTech.Api/Historial/CorreccionesController.cs): crea las correcciones.
- [LectorHistorial.cs](../src/VitaeTech.Api/Historial/LectorHistorial.cs) y [VersionVigente.cs](../src/VitaeTech.Api/Historial/VersionVigente.cs): aplican las correcciones al leer.
- [HistorialModeloTests.cs](../tests/VitaeTech.Api.Tests/HistorialModeloTests.cs): `La_base_impide_reescribir_o_borrar_el_historial` prueba con SQL directo, sin pasar por la API.

### Qué pasaría sin eso

La promesa dependería de que nadie se equivocara nunca. Un error en un controlador o un `UPDATE` sin `WHERE` escrito a
mano cambiaría el pasado sin dejar rastro.

### Preguntas de entrevista

**1. ¿Por qué un trigger y no solo no programar la opción de borrar?**
La API tampoco la ofrece, pero eso solo protege el camino que pasa por ella. El trigger protege el dato sin importar
quién llegue: un script, una consola de SQL o un error mío. Son dos capas.

**2. ¿Entonces es imposible alterar el historial?**
No, y conviene decirlo. Quien es dueño de la base puede desactivar un trigger; algunas migraciones lo hacen un momento para
completar datos. Además son triggers por fila, que no se activan con `TRUNCATE`. Protegen contra errores y contra la
aplicación, no contra un administrador de la base con malas intenciones. Para eso harían falta un usuario de base con
menos permisos y copias de seguridad externas.

**3. ¿Cómo combinas "nada se borra" con el derecho a que borren mis datos personales?**
Se borra el dato, no el registro. La cuenta pasa a "Persona eliminada" y sus eventos siguen siendo de ese mismo usuario. Dentro de un texto,
solo el fragmento se cambia por "[dato personal borrado]". El trigger lo permite si se cumplen tres cosas: hay una solicitud abierta en esa
transacción, la columna es de texto libre y lo único distinto es ese fragmento. Cambiar una fecha o un autor sigue prohibido. La constancia la
escribe el mismo trigger: dice quién, cuándo y dónde, nunca qué. Está en
[20261227033022_Supresiones.cs](../src/VitaeTech.Api/Datos/Migraciones/20261227033022_Supresiones.cs) y lo prueba
[SupresionesTests.cs](../tests/VitaeTech.Api.Tests/SupresionesTests.cs). Los PDF ya entregados y las copias de seguridad quedan fuera: hay un
[procedimiento escrito](borrar-los-datos-de-una-persona.md).

**4. ¿Cómo pides la autorización para usar los datos?**
Con un aviso corto y una casilla sin marcar, al crear la contraseña o al entrar. Mientras falte, la API responde 403 a todo lo demás:
tapar la pantalla no bastaría, porque alguien puede llamar a la API sin la app. Se guarda qué versión del texto autorizó cada persona, y
ese texto no se puede cambiar después. Al técnico no se le pide, porque es el responsable de los datos. Los textos son borradores hasta
que los revise una persona calificada.

**5. ¿Por qué no exiges símbolos en la contraseña?**
Porque la gente cumple la regla con lo mismo de siempre: "Password1!". Pesa más el largo, así que se piden 12 caracteres y se rechaza lo que
alguien probaría primero: claves comunes, secuencias, el nombre, el correo o "vitae". La app avisa mientras se escribe, pero la que decide es la
API ([PoliticaContrasena.cs](../src/VitaeTech.Api/Usuarios/PoliticaContrasena.cs)). La regla está escrita dos veces, en C# y en TypeScript, y
las dos se prueban con los mismos casos. Límite honesto: la lista es corta y propia, no una base de contraseñas filtradas.

---

## 7. Concurrencia y 409

### Qué es

Es lo que pasa cuando dos peticiones tocan lo mismo al mismo tiempo. El caso típico: dos pestañas leen el mismo equipo,
las dos lo cambian y la segunda borra sin querer lo que hizo la primera. Se llama *actualización perdida*.

El proyecto usa tres mecanismos:

| Mecanismo | Cómo funciona | Dónde se usa |
|---|---|---|
| **Optimista** | Nadie espera. Al guardar se comprueba que la fila siga como se leyó; si cambió, se rechaza | Confirmar, rechazar, dar de baja, corregir o trasladar un equipo; editar una empresa o un usuario |
| **Regla de la base** | Un índice único o un trigger deja pasar solo a uno | Dos veces la misma etapa, dos servicios abiertos, dos versiones de la parte interna |
| **Pesimista** | El primero bloquea la fila y los demás hacen fila | Renovar la sesión |

Para el optimista se usa `xmin`, una columna que PostgreSQL ya trae en cada fila y que cambia con cada actualización. EF
agrega a su `UPDATE` la condición "y que `xmin` sea el que leí". Si no actualiza ninguna fila, lanza
`DbUpdateConcurrencyException` y la API responde **409**: "El equipo cambió".

Eso solo cuida dos peticiones casi simultáneas. Para un formulario que lleva una hora abierto, la versión tiene que salir de la
pantalla: la API la entrega con el equipo y la app la devuelve al guardar (`versionEquipo`). Si ya no es la vigente, 409. La app
vuelve a pedir los datos y muestra tres cosas por campo: cuando abriste, ahora y lo que escribiste.

### Por qué lo usamos

Que dos personas confirmen el mismo equipo a la vez es raro, y bloquear a todos por si acaso haría esperar sin
necesidad. Para eso sirve el optimista. En la renovación de la sesión sí conviene la fila: varias peticiones con el mismo
token son normales y todas deben recibir la misma respuesta, no un error.

### En qué archivo está

- [EquipoConfiguracion.cs](../src/VitaeTech.Api/Datos/Configuraciones/EquipoConfiguracion.cs): `IsRowVersion` sobre `Version`.
- [RevisionController.cs](../src/VitaeTech.Api/Inventario/RevisionController.cs): compara `VersionEquipo`, y `GuardarRevisionAsync` traduce la excepción a 409.
- [VersionDesactualizada.cs](../src/VitaeTech.Api/Validacion/VersionDesactualizada.cs): el 409 con `codigo`, para que la app lo reconozca.
- [vigencia.ts](../web/src/utilidades/vigencia.ts): `ponerAlDia` junta lo que escribió la persona con los datos nuevos.
- [HistorialController.cs](../src/VitaeTech.Api/Historial/HistorialController.cs): `GuardarAsync`, y [ErroresBaseDatos.cs](../src/VitaeTech.Api/Datos/ErroresBaseDatos.cs), que reconoce qué regla falló.
- [ServicioAutenticacion.cs](../src/VitaeTech.Api/Autenticacion/ServicioAutenticacion.cs): `BloquearSesionesAsync`, con `FOR NO KEY UPDATE`.
- [BarreraDeGuardado.cs](../tests/VitaeTech.Api.Tests/Infra/BarreraDeGuardado.cs): hace que las peticiones de una prueba choquen siempre.

### Qué pasaría sin eso

El segundo en guardar pisaría al primero sin aviso, o un equipo quedaría con dos servicios abiertos. Son errores que casi
nunca aparecen al probar solo en tu computador, y después nadie sabe cómo repetirlos.

### Preguntas de entrevista

**1. Antes de abrir un servicio ya preguntas si hay uno abierto. ¿Por qué no basta?**
Porque entre preguntar y guardar pasa un tiempo. Dos peticiones pueden preguntar a la vez, recibir las dos "no hay" y
guardar las dos. La pregunta sirve para dar un mensaje claro en el caso normal; la garantía la da la base, donde el
trigger bloquea la fila del equipo y cuenta de nuevo.

**2. ¿Cómo pruebas algo que depende del azar?**
Quitando el azar. `BarreraDeGuardado` detiene cada petición justo antes de escribir hasta que llegan todas, así que las
dos ya leyeron el mismo estado. `Dos_confirmaciones_a_la_vez_una_gana_y_la_otra_recibe_409` comprueba que haya un 200, un
409 y un solo evento de confirmación.

**3. ¿Todo 409 es un problema de concurrencia?**
No. 409 significa "choca con el estado actual". También lo devuelvo sin que haya dos personas: si alguien intenta saltarse
una etapa o avanzar un servicio ya entregado. Tampoco todo choque da 409: si la misma invitación se acepta dos veces a la
vez, la segunda recibe 400, igual que con cualquier enlace ya usado.

**4. ¿Por qué la versión es obligatoria y no opcional?**
Porque una protección que se puede olvidar no protege. Si mañana una página nueva no la envía, recibe un 400 y se nota el primer
día. Si fuera opcional, volvería a pisar cambios en silencio.

---

## 8. Pruebas con Testcontainers y sabotajes

### Qué es

Una **prueba de integración** usa el sistema de verdad. Las del backend arrancan la API completa en memoria con
`WebApplicationFactory` y le hacen peticiones HTTP. **Testcontainers** levanta un PostgreSQL 17 real en Docker solo para
esa ejecución, aplica las migraciones y lo elimina al terminar.

Un **sabotaje** es romper una regla a propósito para confirmar que alguna prueba se da cuenta. Si rompo el código y todo
sigue en verde, esa prueba no protegía lo que yo creía. Después se deja el código como estaba.

En la versión 0.5.0 hay 450 pruebas del backend, 405 del frontend (con la API simulada) y 20 de punta a punta, que abren
un navegador contra la API y la base reales.

### Por qué lo usamos

Buena parte de las reglas vive en PostgreSQL: triggers, `xmin`, índices únicos, bloqueos. Una base simulada en memoria no
los tiene, así que las pruebas pasarían sin probar nada de eso.

### En qué archivo está

- [ApiFixture.cs](../tests/VitaeTech.Api.Tests/Infra/ApiFixture.cs): levanta PostgreSQL y la API una vez, y las comparte. Cada prueba crea sus propios datos con ids únicos.
- [tests/VitaeTech.Api.Tests/](../tests/VitaeTech.Api.Tests/): un archivo por tema.
- [web/e2e/](../web/e2e/): las de punta a punta, con Playwright, y la revisión de accesibilidad.
- [trazabilidad.md](trazabilidad.md): qué prueba demuestra cada requisito.

Los sabotajes se hacen a mano y no quedan en el repositorio. Estos se ejecutaron para escribir esta guía, en una copia
aparte y con la suite completa del backend:

| Qué se rompió | Qué prueba lo detectó |
|---|---|
| `HttpOnly = false` en la cookie | `El_login_deja_el_refresh_en_una_cookie_protegida_y_no_en_el_cuerpo` |
| El trigger de `evento` dejó de vigilar el `DELETE` | `La_base_de_datos_impide_borrar_equipos_y_fichas_y_reescribir_eventos` |
| Se quitó el `catch` que convierte el choque en 409 | `Dos_confirmaciones_a_la_vez_una_gana_y_la_otra_recibe_409` |
| El filtro de `Equipo` dejó pasar a cualquier cliente | Cuatro, entre ellas `Cliente_no_ve_ni_toca_los_pendientes_de_otras_empresas` |

Hubo un quinto que **no** hizo fallar nada: quitar del filtro de `Equipo` solo la condición de la membresía. No era un
hueco. Ese filtro pasa por `Empresa`, que tiene su propio filtro con la misma condición, y EF aplica los dos: se ve en el
SQL que genera. Un sabotaje que nadie detecta obliga a averiguar si falta una prueba o si hay otra capa protegiendo.

### Qué pasaría sin eso

Cada cambio sería una apuesta. Y sin sabotajes tendría pruebas en verde sin saber si sirven: una que nunca puede fallar
da una confianza falsa.

### Preguntas de entrevista

**1. ¿Qué diferencia hay entre una prueba unitaria y una de integración, y por qué tienes tantas de integración?**
La unitaria prueba una pieza aislada y es muy rápida. La de integración prueba varias juntas: aquí, desde la petición HTTP
hasta la base. Elegí sobre todo integración porque el riesgo de este proyecto está en la unión de las piezas: permisos,
filtros, SQL y transacciones.

**2. ¿Las pruebas no se estorban si comparten la misma base?**
Cada una crea su empresa, sus usuarios y sus equipos con ids únicos, y solo mira esos. No necesito limpiar entre pruebas,
algo que además los triggers impedirían, porque no dejan borrar el historial.

**3. ¿Tener muchas pruebas demuestra que no hay errores?**
No. Demuestra que los casos que pensé se comportan como espero. Por eso importan más las preguntas que la cantidad: ¿falla
si rompo la regla? ¿Cubre lo que más daño haría? El inicio de sesión desde un celular real, por ejemplo, no lo cubre
ninguna prueba automática y se revisa a mano.

---

## 9. Docker y CI

### Qué es

Una **imagen** de Docker es un paquete con el programa y todo lo que necesita para correr. Un **contenedor** es esa imagen
en ejecución. **Docker Compose** levanta varios a la vez y los conecta: aquí, la API y PostgreSQL.

La **CI** (integración continua) es un computador de GitHub que, en cada push y en cada pull request, descarga el proyecto
limpio y lo revisa. Tiene tres trabajos en paralelo:

1. **Backend:** compila (una advertencia cuenta como error), revisa el formato y ejecuta las pruebas.
2. **Frontend:** lint, pruebas y build, que incluye la revisión de tipos.
3. **Punta a punta:** levanta todo con Docker Compose y prueba en un navegador, con claves creadas al azar para esa
   ejecución.

### Por qué lo usamos

Docker acaba con el "en mi máquina sí funciona": un comando levanta la misma versión de PostgreSQL para todos. La CI
revisa siempre lo mismo, aunque a mí se me olvide.

### En qué archivo está

- [Dockerfile](../src/VitaeTech.Api/Dockerfile): construye la imagen de la API en dos etapas.
- [docker-compose.yml](../docker-compose.yml): la API, la base, el volumen y las variables.
- [.env.example](../.env.example): qué variables hacen falta, sin valores reales. El `.env` verdadero no se sube.
- [ci.yml](../.github/workflows/ci.yml): los tres trabajos.

### Qué pasaría sin eso

Cada persona tendría que instalar PostgreSQL, crear la base y acertar con la versión. Y un error que solo aparece en un
equipo limpio, como un archivo que olvidé subir, lo descubriría quien descargara el proyecto.

### Preguntas de entrevista

**1. ¿Por qué el Dockerfile tiene dos etapas?**
La primera usa la imagen con el SDK, que trae el compilador y pesa más. La segunda parte de una imagen que solo sabe
ejecutar y copia el resultado. La imagen final queda más liviana y con menos cosas que puedan tener fallas de seguridad.
Además corre con un usuario sin privilegios.

**2. Si borro el contenedor de la base, ¿pierdo los datos?**
No, porque están en un **volumen**, que vive fuera del contenedor. Se pierden si borro también el volumen, con
`docker compose down -v`.

**3. ¿Tienes CI y CD?**
Solo CI. La entrega automática (CD) llega con la publicación, en la Fase 6. Hoy la CI me dice si un cambio está sano, pero
no lo publica en ningún servidor. Tampoco tiene permiso para modificar el repositorio: usa `contents: read`.

---

## 10. CORS, HTTPS, certificados y mkcert

### Qué es

- **Origen:** la combinación de esquema, host y puerto. `http://localhost:5173` y `http://localhost:8080` son orígenes
  distintos.
- **CORS:** por defecto, el navegador no deja que una página lea respuestas de otro origen. CORS son las cabeceras con las
  que un servidor dice "a este origen sí".
- **HTTPS:** HTTP cifrado. Nadie en el camino puede leer ni cambiar lo que viaja.
- **Certificado:** el documento que prueba que un servidor es quien dice ser. Lo firma una **autoridad** en la que el
  navegador confía.
- **mkcert:** una herramienta que crea una autoridad propia, solo para desarrollo, y firma certificados con ella.

### Por qué lo usamos

**CORS** queda listo para la Fase 6, si la app y la API viven en direcciones distintas. Acepta un solo origen, el de
`App:UrlFrontend`. En desarrollo casi no interviene, porque Vite reenvía `/api` y el navegador ve un único origen.

**HTTPS y mkcert** hacen falta para probar con un celular. La cookie de la sesión es `Secure`, así que solo viaja por
https. Los navegadores hacen una excepción con `localhost`, pero el celular entra por la IP del computador, donde no hay
excepción. Una autoridad pública no firma certificados para una IP privada; mkcert sí, y el celular confía cuando le
instalo esa autoridad.

### En qué archivo está

- [PoliticaCors.cs](../src/VitaeTech.Api/PoliticaCors.cs) y [CorsTests.cs](../tests/VitaeTech.Api.Tests/CorsTests.cs).
- [certificado-local.mjs](../scripts/certificado-local.mjs): crea el certificado para `localhost` y la IP de la red.
- [docker-compose.red-local.yml](../docker-compose.red-local.yml): la API por https en el puerto 8443.
- [vite.config.js](../web/vite.config.js): el modo `red`, que sirve la app por https con el mismo certificado.
- [probar-desde-el-celular.md](probar-desde-el-celular.md): el paso a paso.

### Qué pasaría sin eso

Sin CORS, una app publicada en otro origen no podría leer las respuestas de la API. Con CORS abierto a cualquiera y con
credenciales se perdería una de las barreras contra otros sitios. Y sin https en la red local, el inicio de sesión desde
el celular funcionaría, pero la sesión se perdería al recargar, porque el navegador no guardaría la cookie.

### Preguntas de entrevista

**1. ¿CORS protege tu API de un atacante?**
No de cualquiera. CORS es una regla que aplica el **navegador**: con `curl` u otro programa no existe. Lo que protege la
API es la autenticación y la autorización. CORS decide qué páginas pueden leer sus respuestas desde el navegador de una
persona.

**2. ¿Por qué no usas `*` como origen permitido?**
Porque la app envía una cookie, y el navegador rechaza la combinación de `*` con credenciales. Además no lo quiero: solo
mi frontend debe leer esas respuestas. `Otro_origen_no_recibe_permiso` lo prueba, incluso con un dominio parecido y con el
mismo dominio por http.

**3. ¿Qué riesgo tiene instalar la autoridad de mkcert en tu celular?**
Que el celular va a creer cualquier certificado firmado por ella. Por eso solo se copia `rootCA.pem`, que es pública. La
llave `rootCA-key.pem` nunca se comparte: con ella se podría suplantar cualquier sitio ante ese celular. Al terminar las
pruebas se quita. Otro detalle: el certificado vale para una IP concreta, así que si el router le asigna otra al
computador hay que generarlo de nuevo, pero la autoridad del celular sigue sirviendo.

---

## 11. Una demo que borra su base sin poner en riesgo la real

### Qué es

La demo deja entrar sin contraseña y cada dos horas borra todo y vuelve a los datos de ejemplo. Es la función más peligrosa del
proyecto: el mismo programa, mal configurado, borraría la base de verdad. Por eso no depende de una sola comprobación, sino de cinco
independientes: es **defensa en profundidad**.

1. El modo demo viene apagado, y el reinicio no es una ruta de la API.
2. En modo demo solo se lee la cadena de conexión de la demo. Si también está la real, la API no arranca.
3. El nombre de la base termina en `_demo`.
4. La base tiene una marca que un trigger solo deja poner cuando no hay personas ni empresas.
5. Otro trigger rechaza `TRUNCATE` si faltan la marca o el nombre.

### Por qué lo usamos

Las tres primeras viven en la configuración, y la configuración se copia mal. Las dos últimas viven en PostgreSQL y no dependen de que mi
código esté bien. Ante una duda, la API **falla al arrancar** y dice por qué, en vez de adivinar.

### En qué archivo está

- [ModoDemo.cs](../src/VitaeTech.Api/Demo/ModoDemo.cs): lee la configuración y no arranca si es ambigua.
- [ReinicioDemo.cs](../src/VitaeTech.Api/Demo/ReinicioDemo.cs): comprueba, vacía y siembra en una sola transacción.
- [CompuertaDemo.cs](../src/VitaeTech.Api/Demo/CompuertaDemo.cs): las peticiones esperan mientras dura el reinicio.
- La migración `MarcaDemo`: la marca y los triggers.
- [BarrerasDemoTests.cs](../tests/VitaeTech.Api.Tests/BarrerasDemoTests.cs): una prueba por cada barrera.

### Qué pasaría sin eso

Un error al copiar una variable de entorno borraría el historial de todos los clientes, sin aviso.

### Preguntas de entrevista

**1. ¿Cómo sabes que las barreras funcionan?**
Apunté el reinicio a una copia restaurada de una base con datos y quité las barreras una por una, hasta dejar solo las de PostgreSQL. En cada paso
comparé una huella de todas las tablas: la copia quedó igual. Y comprobé lo contrario, que en una base de demo sí funciona; sin ese control,
una prueba que nunca borra nada también pasaría.

**2. ¿Por qué `TRUNCATE` y no `DELETE`?**
Porque los triggers del historial prohíben borrar filas, y no quise abrirles una excepción para la demo. `TRUNCATE` no dispara los triggers por
fila, y eso era también un hueco en la base real: ahora tiene el suyo.

**3. ¿La entrada sin contraseña no es una puerta trasera?**
Lo sería si existiera en la aplicación normal. Ahí la ruta no se registra y responde 404, y hay una prueba que lo comprueba. En la demo, por dentro, es
un inicio de sesión normal con una contraseña al azar que cambia en cada reinicio y que nadie ve.
