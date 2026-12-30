# Decisiones

Una entrada por decisión importante: fecha, qué se decidió y por qué. Evita volver a discutir lo mismo.

## Índice por tema

Una decisión que cambió después lo dice en su primera línea.

**Acceso y seguridad**

- 2026-12-15: [autenticación propia con el PasswordHasher de ASP.NET Identity](#2026-12-15-autenticación-propia-con-el-passwordhasher-de-aspnet-identity)
- 2026-12-15: [el aislamiento por empresa vive en filtros globales de EF Core](#2026-12-15-el-aislamiento-por-empresa-vive-en-filtros-globales-de-ef-core)
- 2026-12-15: [refresh token rotativo con detección de reuso](#2026-12-15-refresh-token-rotativo-con-detección-de-reuso)
- 2026-12-15: [cada petición comprueba que el usuario siga vigente](#2026-12-15-cada-petición-comprueba-que-el-usuario-siga-vigente)
- 2026-12-15: [recursos de otra empresa responden 404](#2026-12-15-recursos-de-otra-empresa-responden-404)
- 2026-12-15: [tabla extra `refresh_token`](#2026-12-15-tabla-extra-refresh_token)
- 2026-12-16: [el login trata igual a un usuario sin contraseña y a un correo inexistente](#2026-12-16-el-login-trata-igual-a-un-usuario-sin-contraseña-y-a-un-correo-inexistente)
- 2026-12-16: [la URL de los enlaces de invitación se exige al arrancar](#2026-12-16-la-url-de-los-enlaces-de-invitación-se-exige-al-arrancar)
- 2026-12-16: [la recuperación de contraseña por enlace del admin es temporal](#2026-12-16-la-recuperación-de-contraseña-por-enlace-del-admin-es-temporal)
- 2026-12-16: [límite de intentos por IP, con el limitador de ASP.NET Core](#2026-12-16-límite-de-intentos-por-ip-con-el-limitador-de-aspnet-core)
- 2026-12-16: [el login se limita por correo + IP y por IP (oficinas detrás de NAT)](#2026-12-16-el-login-se-limita-por-correo--ip-y-por-ip-oficinas-detrás-de-nat)
- 2026-12-16: [la dirección del frontend pasa a `App:UrlFrontend`](#2026-12-16-la-dirección-del-frontend-pasa-a-appurlfrontend)
- 2026-12-20: [el refresh token va en una cookie HttpOnly (cambio incompatible)](#2026-12-20-el-refresh-token-va-en-una-cookie-httponly-cambio-incompatible)
- 2026-12-21: [la renovación de la sesión es atómica y perdona unos segundos](#2026-12-21-la-renovación-de-la-sesión-es-atómica-y-perdona-unos-segundos)

**Inventario y etiqueta**

- 2026-12-15: [DELETE de empresa y de usuario desactiva, no borra](#2026-12-15-delete-de-empresa-y-de-usuario-desactiva-no-borra)
- 2026-12-16: [estado `rechazado` para equipos](#2026-12-16-estado-rechazado-para-equipos)
- 2026-12-16: [eventos `confirmacion` y `rechazo` (ampliación del ER)](#2026-12-16-eventos-confirmacion-y-rechazo-ampliación-del-er)
- 2026-12-16: [los datos de un equipo no se editan libremente](#2026-12-16-los-datos-de-un-equipo-no-se-editan-libremente)
- 2026-12-16: [los listados van por páginas (cambio incompatible)](#2026-12-16-los-listados-van-por-páginas-cambio-incompatible)
- 2026-12-16: [librerías de la etiqueta QR](#2026-12-16-librerías-de-la-etiqueta-qr)
- 2026-12-16: [etiqueta de activo en SVG, con fuentes livianas](#2026-12-16-etiqueta-de-activo-en-svg-con-fuentes-livianas)

**Historial y evidencias**

- 2026-12-15: [línea de vida del equipo y etapas de un servicio son dos niveles](#2026-12-15-línea-de-vida-del-equipo-y-etapas-de-un-servicio-son-dos-niveles)
- 2026-12-15: [la última etapa de un servicio se llama Entrega, no Alta](#2026-12-15-la-última-etapa-de-un-servicio-se-llama-entrega-no-alta)
- 2026-12-16: [pendientes para la Fase 3](#2026-12-16-pendientes-para-la-fase-3)
- 2026-12-16: [el historial también se protege en PostgreSQL](#2026-12-16-el-historial-también-se-protege-en-postgresql)
- 2026-12-19: [modelo del historial (Fase 3)](#2026-12-19-modelo-del-historial-fase-3)
- 2026-12-19: [la parte interna vive aparte (RNF-02)](#2026-12-19-la-parte-interna-vive-aparte-rnf-02)
- 2026-12-19: [los adjuntos se guardan en PostgreSQL](#2026-12-19-los-adjuntos-se-guardan-en-postgresql)
- 2026-12-19: [número de orden con una secuencia global](#2026-12-19-número-de-orden-con-una-secuencia-global)
- 2026-12-19: [el historial reemplaza a `/eventos` (cambio incompatible)](#2026-12-19-el-historial-reemplaza-a-eventos-cambio-incompatible)
- 2026-12-19: [cómo se corrige (RF-13)](#2026-12-19-cómo-se-corrige-rf-13)

**Datos personales y traslado**

- 2026-12-16: [privacidad del campo "usuario o área asignada"](#2026-12-16-privacidad-del-campo-usuario-o-área-asignada)
- 2026-12-16: [pendiente para la Fase 5, borrado de datos personales](#2026-12-16-pendiente-para-la-fase-5-borrado-de-datos-personales)
- 2026-12-19: ["asignado a" sale de las versiones guardadas](#2026-12-19-asignado-a-sale-de-las-versiones-guardadas)
- 2026-12-19: [el traslado entre empresas va en la Fase 5](#2026-12-19-el-traslado-entre-empresas-va-en-la-fase-5)
- 2026-12-26: [el traslado (bloque 4 de la Fase 5)](#2026-12-26-el-traslado-bloque-4-de-la-fase-5)
- 2026-12-26: [aviso, política y autorización (bloque 5 de la Fase 5)](#2026-12-26-aviso-política-y-autorización-bloque-5-de-la-fase-5)
- 2026-12-26: [borrado de datos personales (bloque 6 de la Fase 5)](#2026-12-26-borrado-de-datos-personales-bloque-6-de-la-fase-5)
- 2026-12-29: [contraseñas, política pública y borrado (tanda D1 de la Fase 5)](#2026-12-29-contraseñas-política-pública-y-borrado-tanda-d1-de-la-fase-5)

**Diseño**

- 2026-12-15: [identidad visual, una base sobria y tres conceptos del oficio](#2026-12-15-identidad-visual-una-base-sobria-y-tres-conceptos-del-oficio)
- 2026-12-15: [tres tipografías, aprobado](#2026-12-15-tres-tipografías-aprobado)
- 2026-12-15: [errores sin rojo, pero accesibles](#2026-12-15-errores-sin-rojo-pero-accesibles)
- 2026-12-21: [ajustes visuales de la Fase 4](#2026-12-21-ajustes-visuales-de-la-fase-4)
- 2026-12-21: [los tres bocetos y el PDF del historial](#2026-12-21-los-tres-bocetos-y-el-pdf-del-historial)
- 2026-12-23: [prueba en el celular y último ajuste visual](#2026-12-23-prueba-en-el-celular-y-último-ajuste-visual)
- 2026-12-29: [diseño de las páginas públicas, los formularios y los PDF (tanda D1 de la Fase 5)](#2026-12-29-diseño-de-las-páginas-públicas-los-formularios-y-los-pdf-tanda-d1-de-la-fase-5)
- 2026-12-29: [demo que se reinicia sola y carga por partes (tanda D2 de la Fase 5)](#2026-12-29-demo-que-se-reinicia-sola-y-carga-por-partes-tanda-d2-de-la-fase-5)
- 2026-12-29: [detrás de un proxy, la IP real antes de publicar la demo (pendiente para la Fase 6)](#2026-12-29-detrás-de-un-proxy-la-ip-real-antes-de-publicar-la-demo-pendiente-para-la-fase-6)
- 2026-12-29: [con datos reales, las migraciones no se aplican solas (pendiente para la Fase 6)](#2026-12-29-con-datos-reales-las-migraciones-no-se-aplican-solas-pendiente-para-la-fase-6)

**Documentos en PDF**

- 2026-12-20: [informes en PDF con SkiaSharp](#2026-12-20-informes-en-pdf-con-skiasharp)
- 2026-12-20: [la orden de servicio identifica a las dos partes](#2026-12-20-la-orden-de-servicio-identifica-a-las-dos-partes)

**App**

- 2026-12-20: [base del frontend](#2026-12-20-base-del-frontend)
- 2026-12-20: [ajustes del bloque 3 tras la revisión del dueño](#2026-12-20-ajustes-del-bloque-3-tras-la-revisión-del-dueño)
- 2026-12-20: [consulta en el frontend (bloque 4 de la Fase 4)](#2026-12-20-consulta-en-el-frontend-bloque-4-de-la-fase-4)
- 2026-12-20: [trabajo del técnico en el frontend (bloque 5 de la Fase 4)](#2026-12-20-trabajo-del-técnico-en-el-frontend-bloque-5-de-la-fase-4)
- 2026-12-21: [bloque 5c, los requisitos que faltaban (RF-15, RF-16 y RF-18)](#2026-12-21-bloque-5c-los-requisitos-que-faltaban-rf-15-rf-16-y-rf-18)
- 2026-12-20: [https en la red local para probar desde un celular](#2026-12-20-https-en-la-red-local-para-probar-desde-un-celular)

**Planes y cierres**

- 2026-12-16: [las fases siguen el mapa del proyecto (8 fases)](#2026-12-16-las-fases-siguen-el-mapa-del-proyecto-8-fases)
- 2026-12-20: [plan de la Fase 4 (vistas y PDF)](#2026-12-20-plan-de-la-fase-4-vistas-y-pdf)
- 2026-12-20: [plan del bloque 5 (trabajo del técnico) y bloque 5b](#2026-12-20-plan-del-bloque-5-trabajo-del-técnico-y-bloque-5b)
- 2026-12-20: [plan del bloque 5b (correcciones y administración)](#2026-12-20-plan-del-bloque-5b-correcciones-y-administración)
- 2026-12-21: [cierre de la Fase 4](#2026-12-21-cierre-de-la-fase-4)
- 2026-12-21: [arreglos del repaso de la Fase 4](#2026-12-21-arreglos-del-repaso-de-la-fase-4)
- 2026-12-26: [plan de la Fase 5 y sus seis decisiones](#2026-12-26-plan-de-la-fase-5-y-sus-seis-decisiones)
- 2026-12-26: [contrato entre la app y la API, pie oscuro e índice (bloque 1 de la Fase 5)](#2026-12-26-contrato-entre-la-app-y-la-api-pie-oscuro-e-índice-bloque-1-de-la-fase-5)
- 2026-12-26: [editar desde una pantalla vieja (bloque 2 de la Fase 5)](#2026-12-26-editar-desde-una-pantalla-vieja-bloque-2-de-la-fase-5)
- 2026-12-26: [pruebas con datos propios y sin depender de la velocidad](#2026-12-26-pruebas-con-datos-propios-y-sin-depender-de-la-velocidad)
- 2026-12-26: [cada registro es de la empresa que tenía el equipo (bloque 3 de la Fase 5)](#2026-12-26-cada-registro-es-de-la-empresa-que-tenía-el-equipo-bloque-3-de-la-fase-5)

**Herramientas y licencia**

- 2026-12-15: [.NET 10 (LTS) en lugar de .NET 8](#2026-12-15-net-10-lts-en-lugar-de-net-8)
- 2026-12-15: [dependencias transitivas fijadas](#2026-12-15-dependencias-transitivas-fijadas)
- 2026-12-15: [licencia, por decidir](#2026-12-15-licencia-por-decidir)
- 2026-12-15: [FluentAssertions descartado](#2026-12-15-fluentassertions-descartado)
- 2026-12-19: [pendiente para la Fase 6, Swagger en producción](#2026-12-19-pendiente-para-la-fase-6-swagger-en-producción)

## 2026-12-15: .NET 10 (LTS) en lugar de .NET 8

El soporte de .NET 8 terminó el 10 de noviembre de 2026. .NET 10 es la versión LTS vigente (soporte hasta noviembre
de 2028). Los paquetes de Microsoft se fijan en 10.0.x aunque existan 11.x: .NET 11 no es LTS.

## 2026-12-15: autenticación propia con el PasswordHasher de ASP.NET Identity

**Choca con el PLAYBOOK §16**, que dice: "nunca guardar ni procesar contraseñas en código propio" y delegar en un
proveedor (Firebase Authentication). Esa sección está pensada para sitios estáticos con Firebase en plan gratuito.
Vitae Tech es un backend propio en .NET exigido por el documento de grado, sin registro público.

Para reducir el riesgo:
- Solo se guarda el hash (PBKDF2 de ASP.NET Identity: HMAC-SHA512, sal aleatoria, 100 000 iteraciones), nunca la
  contraseña.
- Mismo 401 y mismo mensaje para correo inexistente, clave incorrecta o cuenta inactiva; con correo inexistente igual
  se verifica un hash señuelo para que el tiempo de respuesta no delate qué correos existen.
- Refresh tokens guardados como hash SHA-256, rotativos, con detección de reuso.

Aprobado por el dueño el 2026-12-15.

## 2026-12-15: el aislamiento por empresa vive en filtros globales de EF Core

Un solo lugar (`VitaeDbContext`) en vez de un filtro repetido en cada endpoint: un endpoint nuevo queda protegido sin
hacer nada. El alcance por defecto es `Ninguno`: el admin ve todo solo porque su rol se lo concede de forma explícita.
Las membresías no van dentro del JWT: se consultan en cada petición, así quitar una corta el acceso al instante.

## 2026-12-15: refresh token rotativo con detección de reuso

> En parte reemplazada: desde el 2026-12-21, un token recién usado tiene 10 segundos de margen. Ver [la renovación de la sesión es atómica y perdona unos segundos](#2026-12-21-la-renovación-de-la-sesión-es-atómica-y-perdona-unos-segundos).

Cada renovación invalida el refresh token usado y entrega uno nuevo. Si alguien presenta uno ya rotado, se asume robo
y se revocan **todas** las sesiones del usuario (también la legítima). Es más estricto que revocar solo la cadena de
ese dispositivo, pero más simple y seguro.

## 2026-12-15: cada petición comprueba que el usuario siga vigente

Además de validar la firma del JWT, se consulta en la base que el usuario siga activo, sin datos borrados y con el
mismo rol. Cuesta una consulta por petición (por clave primaria) y a cambio desactivar a alguien corta su acceso sin
esperar a que venza el token (15 minutos).

## 2026-12-15: DELETE de empresa y de usuario desactiva, no borra

> En parte reemplazada: el equipo tampoco se borra, se da de baja. Ver [el historial también se protege en PostgreSQL](#2026-12-16-el-historial-también-se-protege-en-postgresql).

`equipo.registrado_por` apunta al usuario y el historial de las fases siguientes apuntará a empresas y equipos.
Borrar rompería esas referencias. El borrado de datos personales (Ley 1581) es una fase propia.
El DELETE de equipo sí borra en esta fase porque aún no hay historial; cuando lo haya, se reemplaza por la baja.

## 2026-12-15: recursos de otra empresa responden 404

Responder 403 confirmaría que el equipo existe. Con 404 un cliente no puede averiguar ids de otras empresas.

## 2026-12-15: tabla extra `refresh_token`

No está en el diagrama ER del documento de grado. Es infraestructura de autenticación, no del dominio.

## 2026-12-15: dependencias transitivas fijadas

- `Microsoft.Bcl.Cryptography` 10.0.16: la 10.0.2 que trae `Microsoft.IdentityModel.Tokens` tiene una vulnerabilidad
  alta conocida (GHSA-jhxf-6qff-p2jg).
- EF Core 10.0.16 en API y pruebas: Npgsql traía la 10.0.15 y chocaba con la del paquete Design.

## 2026-12-15: licencia, por decidir

El dueño decide la licencia más adelante (puede depender del reglamento de propiedad intelectual de la universidad
para proyectos de grado). Mientras tanto no hay archivo `LICENSE` ni insignia de licencia en el README. Sin licencia,
el código queda con todos los derechos reservados por defecto. Hay que decidirlo antes de hacer público el
repositorio o de aceptar contribuciones.

## 2026-12-15: FluentAssertions descartado

Desde la versión 8 su licencia es comercial. Las pruebas usan los `Assert` de xUnit.

## 2026-12-15: identidad visual, una base sobria y tres conceptos del oficio

> En parte reemplazada: VT323 va también en el nombre de la marca. Ver [prueba en el celular y último ajuste visual](#2026-12-23-prueba-en-el-celular-y-último-ajuste-visual).

Una primera propuesta (tema oscuro, un acento y una sans) se sentía como cualquier SaaS. La identidad sale ahora de
metáforas del oficio del técnico, cada una dueña de un momento del producto y sin mezclarse en la misma pantalla:
la pantalla de arranque (voz del sistema), la orden de servicio con copias (lo que se imprime y se firma) y la
historia clínica (vocabulario de etapas y etiqueta de activo, sin electrocardiograma). El detalle y los tokens están
en la sección Diseño de `CLAUDE.md`.

- **Un solo azul, `#0018A8`,** para la BIOS, la tinta de sello y el acento del tema claro: pasa AA en todos esos usos
  (9,51:1 en el peor papel). En el tema oscuro no pasa (1,35:1), así que el acento ahí es el mismo tono aclarado,
  `#8596FF`.
- **Rojo solo para el consecutivo.** Por eso los dos sellos van en azul y se distinguen por texto y borde.
- **Tres tipografías** (Instrument Sans, VT323, IBM Plex Mono). Choca con la guía maestra de diseño, que pide una o
  dos familias; el dueño lo decidió así porque VT323 solo vive en los momentos de arranque y la monoespaciada cumple
  una función (seriales y campos de la boleta).
- En la Fase 1 solo se aplica la pantalla de arranque: banner del README, insignias y tema de Swagger.

## 2026-12-15: tres tipografías, aprobado

> En parte reemplazada: VT323 va también en el nombre de la marca. Ver [prueba en el celular y último ajuste visual](#2026-12-23-prueba-en-el-celular-y-último-ajuste-visual).

El dueño aprueba Instrument Sans, VT323 e IBM Plex Mono pese a que la guía maestra pide una o dos familias. Las tres
son OFL y van autoalojadas en woff2; VT323 solo aparece en los momentos de arranque.

## 2026-12-15: la última etapa de un servicio se llama Entrega, no Alta

"Alta" chocaba con el evento `alta` del modelo, que significa registrar el equipo en el inventario. Las etapas de un
servicio quedan: Ingreso, Diagnóstico, Tratamiento y Entrega. El botón que cierra un servicio dice "Registrar entrega".

(El sello EN REVISIÓN pasó a EN CURSO el 2026-12-29.) Los sellos de la orden siguen la etapa: **EN REVISIÓN** (borde simple) durante Ingreso, Diagnóstico y Tratamiento;
**ENTREGADO** (borde doble) en Entrega.

## 2026-12-15: errores sin rojo, pero accesibles

El rojo es solo del número consecutivo. Los errores de validación se reconocen sin color: icono, texto y borde en
los colores de la base. Para lectores de pantalla, cada mensaje se liga a su campo con `aria-describedby` y se
anuncia con `aria-live`.

## 2026-12-15: línea de vida del equipo y etapas de un servicio son dos niveles

> Los "cambios al modelo para fases futuras" quedaron definidos en [modelo del historial (Fase 3)](#2026-12-19-modelo-del-historial-fase-3).

- **Línea de vida del equipo:** todos sus eventos en el tiempo, como en el ER: alta, servicios, cambios de
  componente, traslados, correcciones y baja.
- **Etapas de un servicio:** Ingreso, Diagnóstico, Tratamiento y Entrega, dentro de cada evento de tipo servicio.

En la ficha, la línea de vida lista los eventos y solo el servicio en curso despliega sus etapas.

**Cambios al modelo para fases futuras** (la Fase 1 no se toca; no hay eventos todavía):
- `Servicio` necesita su etapa actual (`ingreso`, `diagnostico`, `tratamiento`, `entrega`, como texto con CHECK) y la
  fecha en que entró a cada etapa. Opción más simple: un campo `etapa` y cuatro fechas opcionales. Opción con más
  trazabilidad: una tabla de cambios de etapa (servicio, etapa, fecha, autor). Se decide al diseñar la fase de
  historial.
- `Servicio` necesita un número de orden consecutivo (`numero_orden`, único y asignado por la base con una secuencia)
  para imprimirlo en rojo en la orden de servicio.
- La firma del cliente al recibir el equipo puede guardarse como una `Evidencia` de tipo firma.

## 2026-12-16: las fases siguen el mapa del proyecto (8 fases)

El mapa del proyecto define ocho fases después de la planeación: 1 Base y acceso, 2 Inventario, 3 Historial,
4 Vistas y PDF, 5 Legal y pulido, 6 Publicación, 7 Reportes en Power BI y 8 Automatizaciones con n8n. El README,
el banner y CLAUDE.md usaban seis fases con otros nombres; se alinean al mapa. El MVP que se sustenta como trabajo de
grado son las fases 1 a 6; la 7 y la 8 son extensiones posteriores.

## 2026-12-16: estado `rechazado` para equipos

El admin puede rechazar un equipo pendiente (RF-08). Se agrega el estado `rechazado` en lugar de reutilizar
`de_baja`: "de baja" significa que el equipo existió y se retiró; un rechazo suele ser un registro duplicado o con
datos que no se pudieron verificar. Un equipo rechazado no se borra (RNF-03) y conserva sus eventos.

## 2026-12-16: eventos `confirmacion` y `rechazo` (ampliación del ER)

El ER define los eventos Alta, Servicio, CambioComponente, Traslado, Correccion y Baja. La revisión del admin (RF-08)
también debe quedar en la línea de vida con autor y fecha, así que se agregan dos tipos: `confirmacion` (puede
guardar la versión anterior de los datos si el admin los corrigió al confirmar) y `rechazo` (con motivo
obligatorio). En la Fase 2 la tabla `evento` solo tiene los tipos `alta`, `confirmacion`, `rechazo` y `baja`; los
demás llegan en la Fase 3.

## 2026-12-16: los datos de un equipo no se editan libremente

> La edición de un equipo activo quedó definida en [cómo se corrige (RF-13)](#2026-12-19-cómo-se-corrige-rf-13).

El `PUT /api/equipos/{id}` de la Fase 1 permitía cambiar cualquier dato, incluido el estado, sin dejar rastro. Desde
la Fase 2 el estado solo cambia con eventos (alta, confirmación, rechazo, baja). Las correcciones de un equipo
pendiente se hacen al confirmarlo. Editar un equipo activo espera a la Fase 3, como evento de corrección o de cambio
de componente.

## 2026-12-16: librerías de la etiqueta QR

- **Net.Codecrete.QrCodeGenerator** (MIT, sin dependencias) para generar el QR. Entrega la matriz de módulos y la
  etiqueta SVG se dibuja a mano con el estilo de la etiqueta de activo.
- **ZXing.Net** solo en el proyecto de pruebas, para decodificar el QR generado y comprobar su contenido.
- Formato SVG: vectorial, nítido al imprimir a cualquier tamaño y liviano. El PDF queda para la Fase 4.

## 2026-12-16: privacidad del campo "usuario o área asignada"

> Completada por ["asignado a" sale de las versiones guardadas](#2026-12-19-asignado-a-sale-de-las-versiones-guardadas) y por el [plan de la Fase 5](#2026-12-26-plan-de-la-fase-5-y-sus-seis-decisiones).

La ficha pide a quién está asignado el equipo. Puede terminar guardando el nombre de una persona (dato personal,
Ley 1581). Se deja como texto libre y la documentación sugiere escribir el área o el cargo, no el nombre. Queda
pendiente para la Fase 5 (legal): aviso, autorización y borrado a solicitud.

## 2026-12-16: pendientes para la Fase 3

- **Lo que busca el cliente** (obligatorio en la ficha del mapa, "primera visita") se guarda como el primer servicio
  del historial. El evento `servicio` llega en la Fase 3: ahí, confirmar un alta pedirá registrar ese primer
  servicio.
- **La foto del equipo** (opcional en la ficha) necesita adjuntos. Llega en la Fase 3 con la evidencia y el límite
  y la compresión de archivos (RNF-11).
- **Paginar los eventos de un equipo.** En la Fase 2 `GET /api/equipos/{id}/eventos` devuelve la lista completa
  porque un equipo tiene pocos eventos. Con los servicios de la Fase 3 la línea de vida crece: revisar si se pagina.

> Los tres quedaron resueltos en la Fase 3 (`v0.3.0`): confirmar un alta exige `loQueBuscaCliente` y abre el primer
> servicio; la foto llega con los adjuntos (`POST /api/equipos/{id}/foto`); y `/historial`, paginado, reemplaza a
> `/eventos`. Ver las entradas del 2026-12-19.

## 2026-12-16: el historial también se protege en PostgreSQL

RNF-03 no depende solo de que la API no tenga un DELETE. La migración `Eventos` agrega triggers que rechazan
modificar o borrar filas de `evento` y borrar filas de `equipo` y `ficha_tecnica`, con el error `restrict_violation`.
Así el historial se conserva aunque alguien se conecte directo a la base. Los equipos que ya existían recibieron su
evento de alta, y los que ya estaban de baja, un evento de baja que dice que no se guardó el motivo ni quién la hizo.

## 2026-12-16: pendiente para la Fase 5, borrado de datos personales

> En parte reemplazada: un dato personal dentro de un evento se tacha por un camino controlado. Ver [borrado de datos personales](#2026-12-26-borrado-de-datos-personales-bloque-6-de-la-fase-5).

El borrado de datos personales a solicitud del titular (RF-21, Ley 1581) debe **anonimizar** al usuario: reemplazar su
nombre, correo y demás datos personales, y marcar `datos_borrados_en`. No borra la fila del usuario ni toca sus
eventos: los eventos siguen apuntando al mismo `autor_id`, que pasa a mostrar un nombre anónimo. El diseño de esa
fase debe tener en cuenta los triggers de la entrada anterior: no se puede reescribir ni borrar un evento, así que
ningún dato personal debe vivir dentro de un evento (por ejemplo, en el motivo o en la versión anterior de una
confirmación) sin un plan para tratarlo.

## 2026-12-16: el login trata igual a un usuario sin contraseña y a un correo inexistente

Un usuario creado sin contraseña (espera su invitación) no tiene hash. Si el login simplemente fallara al no
encontrar hash, respondería más rápido que con una contraseña incorrecta: verificar un hash PBKDF2 tarda a propósito.
Esa diferencia de tiempo delataría qué correos tienen una invitación pendiente. Por eso el login, en ese caso,
verifica la contraseña contra un hash señuelo, igual que cuando el correo no existe, y responde el mismo 401.

No hay prueba automática de los tiempos: las pruebas que miden tiempos de respuesta son inestables (dependen de la
carga de la máquina y del runner de CI) y darían falsos fallos. Lo que sí se prueba es el comportamiento: mismo 401
y mismo mensaje.

## 2026-12-16: la URL de los enlaces de invitación se exige al arrancar

> El nombre de la opción cambió. Ver [la dirección del frontend pasa a `App:UrlFrontend`](#2026-12-16-la-dirección-del-frontend-pasa-a-appurlfrontend).

`Invitaciones:UrlApp` solo trae valor en Development (`http://localhost:5173`). En cualquier otro entorno llega por la
variable `Invitaciones__UrlApp`. Si falta o no es una dirección http o https, la API no arranca. En Production
tampoco arranca si apunta a localhost o a una IP de loopback: los enlaces no abrirían en el equipo del cliente.

## 2026-12-16: la recuperación de contraseña por enlace del admin es temporal

Hoy, si alguien olvida su contraseña, el admin genera un enlace de invitación nuevo y se lo comparte (Vitae Tech no
envía correos). Es una solución temporal: la recuperación por correo, en la que el usuario la pide sin pasar por el
técnico, llega en la Fase 6. *Cambiado el 2026-12-21: antes iba en la Fase 8, que queda fuera de lo que se sustenta.*

## 2026-12-16: límite de intentos por IP, con el limitador de ASP.NET Core

> Reemplazada para el login por la entrada "el login se limita por correo + IP y por IP". El pendiente de la Fase 6
> sigue vigente.

Login, renovación de sesión y aceptar invitación admiten 5 peticiones por minuto por IP, cada ruta con su propio
cupo (configurable en `LimiteIntentos`). Al pasarse, 429 con `Retry-After`. Se usa el limitador que trae ASP.NET
Core, sin paquetes nuevos; los cupos viven en memoria, lo que basta con una sola instancia de la API.

Pendiente para la Fase 6 (publicación): detrás de un proxy inverso todas las peticiones llegan con la IP del proxy y
compartirían un solo cupo. Al publicar hay que configurar `ForwardedHeaders` con la IP del proxy de confianza, para
que el límite use la IP real del cliente sin creerle a cualquier cabecera `X-Forwarded-For`.

## 2026-12-16: los listados van por páginas (cambio incompatible)

> En parte reemplazada: los eventos de un equipo también van por páginas. Ver [el historial reemplaza a `/eventos` (cambio incompatible)](#2026-12-19-el-historial-reemplaza-a-eventos-cambio-incompatible).

`GET /api/equipos`, `/api/empresas` y `/api/usuarios` responden `{elementos, pagina, tamano, total}` en lugar de
un arreglo, con `?pagina` (desde 1) y `?tamano` (20 por defecto, máximo 100). Rompe a cualquier cliente que
esperara un arreglo; como el frontend aún no existe, es el momento de hacerlo. Las listas acotadas a un recurso
(membresías de un usuario, eventos de un equipo) no se paginan.

## 2026-12-16: el login se limita por correo + IP y por IP (oficinas detrás de NAT)

> En parte reemplazada: `Retry-After` dice lo que falta de verdad, no la ventana completa. Ver [arreglos del repaso de la Fase 4](#2026-12-21-arreglos-del-repaso-de-la-fase-4).

En las oficinas de los clientes varios computadores salen a internet con la misma IP pública (NAT). Con un solo
límite de 5 intentos por minuto por IP, una persona que se equivoca de clave bloquearía el login de toda la oficina.
Por eso el login tiene dos límites combinados; basta con que uno se agote para responder 429:

- **Por correo + IP: 5 por minuto.** Frena a quien prueba claves contra una cuenta. Los demás correos de la misma
  oficina no se ven afectados.
- **Solo por IP: 30 por minuto.** Frena a quien prueba muchas cuentas desde un mismo lugar; deja margen para una
  oficina entera que entra a la misma hora.

La renovación de sesión tiene su propio límite, más alto (60 por minuto por IP), porque es tráfico de la propia app.
Aceptar invitación sigue en 5 por minuto por IP. Todos los cupos se configuran en `LimiteIntentos`.

El límite del login se aplica dentro de la acción y no en el middleware, porque necesita el correo, que viene en el
cuerpo de la petición. Las tres rutas responden igual al pasarse: 429, `Retry-After` y el mismo mensaje.

El cupo se recupera solo al terminar la ventana de 60 segundos. No hay prueba automática de esa recuperación:
habría que esperar el minuto completo o simular el reloj del limitador.

## 2026-12-16: etiqueta de activo en SVG, con fuentes livianas

`GET /api/equipos/{id}/etiqueta` devuelve una placa plateada de 60 × 30 mm (concepto A) con el QR, el código VT y el
serial, o el código interno si no hay serial. No lleva ningún otro dato: ni empresa, ni ficha, ni marca o modelo. La
etiqueta va pegada al equipo y cualquiera puede leerla.

- **Fuentes.** Se reutilizan los woff2 que ya usa Swagger, con sus licencias OFL al lado. Los textos fijos ("Vitae
  Tech", "Activo inventariado") van convertidos a trazos una sola vez con `docs/etiqueta/generar-trazos.js`, que lee
  la Instrument Sans variable en su peso por defecto (400). Solo se incrusta IBM Plex Mono 500, subconjunto latino,
  para el código VT y el serial. Cada etiqueta pesa unos 32 KB.
- **QR.** Codifica `{UrlApp}/equipos/{códigoVT}` con corrección de errores Q (25 %), para que siga leyéndose con la
  etiqueta algo rayada. La página del frontend pide sesión y consulta `GET /api/equipos/codigo/{código}`, que respeta
  el rol: un cliente recibe 404 para un equipo ajeno. `UrlApp` es la misma variable de las invitaciones.
- **Solo equipos activos.** Un equipo pendiente, rechazado o de baja no tiene etiqueta (409).
- **Textos largos.** El código y el serial se achican para caber en la columna y, si aun así no caben, se recortan
  con "…". La fuente es monoespaciada, así que el ancho se calcula exacto.
- **Seguridad.** El SVG se arma con un generador XML que escapa los datos del equipo, y se sirve con
  `Content-Security-Policy: default-src 'none'`. Si alguien lo abre directamente en el navegador, no puede ejecutar
  nada ni cargar recursos externos.

## 2026-12-16: la dirección del frontend pasa a `App:UrlFrontend`

`Invitaciones:UrlApp` se renombra a `App:UrlFrontend` (variable `App__UrlFrontend`), porque ya no la usan solo las
invitaciones: también el QR de la etiqueta. Las reglas de las entradas anteriores siguen igual: solo Development
trae valor, fuera de Development es obligatoria y en Production no puede apuntar a localhost. `Invitaciones` queda
solo con `HorasVigencia`.

## 2026-12-19: modelo del historial (Fase 3)

> En parte reemplazada: el cliente sí cuenta qué le pasa al equipo al registrarlo. Ver [arreglos del repaso de la Fase 4](#2026-12-21-arreglos-del-repaso-de-la-fase-4).

`evento` sigue siendo el eje de la línea de vida: una sola tabla, inmutable por trigger, con el tipo como
discriminador. Cada tipo nuevo guarda su detalle en su propia tabla del ER, unida 1 a 1 a su fila de `evento`
(la llave es `evento_id`): `servicio`, `cambio_componente` y `correccion`. Así el historial se lista desde una sola
tabla y cada detalle vive aparte, como en el ER. Los tipos de la Fase 2 (alta, confirmación, rechazo, baja) no se
migran: no se gana nada.

Ampliaciones del ER:

- **`etapa_servicio`.** El ER pone diagnóstico, solución propuesta, lo que se hizo y el porqué dentro de Servicio,
  pero un servicio avanza en días distintos y la fila del evento no se edita. Cada etapa es una fila nueva, con su
  fecha, su autor y lo que se supo en ella: Ingreso (lo que busca el cliente, en `servicio`), Diagnóstico
  (diagnóstico y solución propuesta), Tratamiento (lo que se hizo, por qué y los cambios) y Entrega (observación).
  Es la opción "con más trazabilidad" de la entrada del 2026-12-15. Las etapas solo avanzan, una vez cada una.
- **`correccion.version_nueva`.** El original no cambia, así que lo corregido se guarda en la corrección. El
  historial muestra la versión vigente marcada como corregida.
- **`adjunto`, separado de `evidencia`.** Las evidencias se listan sin cargar los archivos y la foto de la ficha usa la
  misma tabla. Cada adjunto pertenece a un equipo, y por él pasa el filtro de empresa.
- **`cambio_componente.clase` y `campo_ficha`.** RF-10 habla de "componentes o software". Si el cambio toca un campo
  de la ficha (RAM, almacenamiento, procesador, sistema operativo…), la ficha se actualiza en la misma transacción.
- **`evento_interno` con versiones.** Es la ParteInterna del ER. Cambiar el precio o las notas crea una versión
  nueva con motivo; la anterior se conserva (RNF-03).
- **`correccion_dato_personal`.** Ver la entrada de privacidad más abajo.

Reglas aprobadas por el dueño:

- Un equipo tiene como máximo un servicio abierto (sin Entrega) a la vez.
- Un servicio ya terminado puede registrarse de una vez, con todas sus etapas: el técnico muchas veces anota después
  de trabajar.
- Los cambios de componente solo se registran dentro de un servicio.
- Confirmar un alta exige "lo que busca el cliente" y abre el primer servicio en Ingreso (cambio incompatible del
  endpoint de confirmación). En el alta que hace el admin es opcional. El cliente no lo escribe en su alta.
- Se puede corregir: las etapas de un servicio, los cambios de componente y los datos del equipo y su ficha. No se
  corrigen alta, confirmación, rechazo, baja ni otra corrección. Editar un equipo activo es una corrección.
- El cliente ve el motivo y la versión anterior de cada corrección: es la historia de su propio equipo. La parte
  interna no la ve nunca.
- Todas las evidencias son visibles para el cliente. Un adjunto interno, si algún día hace falta, irá en otra tabla.
- La foto de la ficha la sube solo el admin en esta fase.
- **Precio en pesos colombianos, entero** (sin decimales), como en Moss Taste.

## 2026-12-19: la parte interna vive aparte (RNF-02)

Notas internas, precio y tiempo invertido van en `evento_interno`, nunca en una tabla o un DTO que vea el cliente.
No basta con ocultarlos en pantalla; se protegen en cuatro capas:

1. Tabla propia, sin ninguna relación desde `Evento` o `Equipo`: nadie puede traerla por error al consultar un evento.
2. Filtro global que solo la deja ver con alcance `Total`: una consulta hecha como cliente sale vacía.
3. Endpoints y DTOs propios, solo para el admin; los DTOs del cliente no tienen esas propiedades.
4. Una prueba que llama como cliente a **todas** las rutas de la API con valores centinela en la parte interna y
   falla si alguno aparece. Si alguien agrega una ruta sin decirle a la prueba cómo llamarla, la prueba también falla.

## 2026-12-19: los adjuntos se guardan en PostgreSQL

`adjunto` guarda el archivo en una columna `bytea`, detrás de una interfaz (`IAlmacenAdjuntos`).

- **Aislamiento:** pasa por los mismos filtros globales; la regla "el aislamiento vive solo en `VitaeDbContext`"
  sigue siendo cierta. Con archivos en disco habría un segundo camino de acceso que proteger aparte.
- **Consistencia:** el archivo se guarda en la misma transacción que la evidencia, lo protegen los mismos triggers y
  queda en un solo respaldo.
- **Volumen estimado** (no medido): 1 a 2 GB por año para un técnico independiente, ya comprimido.
- Descartados: disco (volúmenes, respaldos y permisos por separado) y almacenamiento externo (dependencia, costo y
  credenciales desde ya). Con la interfaz, mover los archivos en la Fase 6 no toca los controladores.

Límites (configurables): 10 MB por archivo, 20 evidencias por servicio, 2048 px por el lado largo y 40 megapíxeles
por imagen. Tipos validados por los primeros bytes, nunca por la extensión ni por el `Content-Type` del navegador:
fotos y capturas en JPEG, PNG o WebP (se vuelven a codificar: fotos en JPEG, capturas en PNG, siempre sin metadatos,
porque el GPS del EXIF revela dónde está el cliente), PDF tal cual y texto UTF-8 comprimido con Brotli. Prohibidos SVG,
HTML, ejecutables, ZIP y Office. No hay antivirus: lo mitigan la lista blanca y la recodificación.

Librería de imágenes: **SkiaSharp 4.159.0** con **SkiaSharp.NativeAssets.Linux.NoDependencies 4.159.0**, ambas MIT.
Se descarta SixLabors.ImageSharp 4.1.4: su licencia (Six Labors Split License) es Apache 2.0 solo bajo condiciones
(software open source o ingresos menores a 1 millón de dólares al año) y la licencia del repo sigue por decidir.
Funciona en la imagen de la API (`aspnet:10.0`, Ubuntu 24.04), que ya trae `libSkiaSharp.so`.

Cómo quedó (bloque 5):

- **Orden de las revisiones:** primero el tamaño (10 MB, 413), luego los primeros bytes (415), luego los megapíxeles
  leyendo solo la cabecera (413), y solo entonces se descomprime. Una imagen de 50 megapíxeles puede pesar menos de
  100 bytes. El límite de 20 evidencias se revisa en la aplicación (409); no hay trigger porque no protege nada que el
  historial necesite.
- **Las descargas no se pueden interpretar como página:** se entregan con el tipo guardado, `X-Content-Type-Options:
  nosniff`, `Content-Security-Policy: default-src 'none'; sandbox` y `Cache-Control: private, no-store`. Las imágenes
  van en línea; el PDF y el texto, como descarga. El nombre del archivo lo pone la API (`evidencia-{id}.pdf`), nunca el
  que subió el usuario.
- **La foto de la ficha es una corrección del equipo:** `POST /api/equipos/{id}/foto` guarda
  `{"ficha":{"fotoAdjuntoId":...}}` como versión anterior y nueva, con un motivo por defecto. La foto anterior no se
  borra y el historial muestra el cambio. Pasa por el mismo control de concurrencia que las demás correcciones.
- **Tope de la petición:** 30 MB. Una petición más grande la corta Kestrel antes de llegar al controlador, así que el
  cliente ve la conexión cerrada en vez de un 413 con cuerpo. Entre 10 y 30 MB sí recibe el 413 con su mensaje.
- El SHA-256 se comprueba al leer: si el archivo guardado se dañó, la API responde 500 en vez de entregarlo.

## 2026-12-19: número de orden con una secuencia global

`servicio.numero_orden` sale de una secuencia de PostgreSQL que empieza en 1. Puede dejar huecos si una transacción
falla; se acepta porque una orden de servicio no es una factura. Si el dueño quiere seguir la numeración de un
talonario en papel, se cambia con `ALTER SEQUENCE … RESTART` antes de tener datos reales.

## 2026-12-19: el historial reemplaza a `/eventos` (cambio incompatible)

`GET /api/equipos/{id}/historial` lista la línea de vida en orden cronológico (del más antiguo al más reciente),
paginada con la misma `Paginacion` de los listados (20 por defecto, máximo 100). Cada evento trae su detalle y el
mismo DTO sirve a los dos roles, porque no tiene ningún campo interno. Reemplaza a `GET /api/equipos/{id}/eventos`.
Resuelve el pendiente "paginar los eventos de un equipo".

## 2026-12-19: "asignado a" sale de las versiones guardadas

Las versiones anteriores y nuevas que guardan las correcciones y las confirmaciones son inmutables. Si guardaran el
"asignado a" de la ficha (puede ser el nombre de una persona), la Fase 5 no podría borrarlo. Desde la Fase 3 ese campo
no entra en las versiones: su cambio queda en `correccion_dato_personal` (corrección, campo, valor anterior y nuevo),
la única tabla del historial que la Fase 5 podrá anonimizar. Las versiones de confirmaciones de la Fase 2 solo existen
en desarrollo y pruebas, así que la migración las limpia.

## 2026-12-19: el traslado entre empresas va en la Fase 5

> Definido en el [plan de la Fase 5](#2026-12-26-plan-de-la-fase-5-y-sus-seis-decisiones).

El ER tiene el evento Traslado, pero RF-10 a RF-14 no lo piden. Implica decidir qué parte del historial ve la empresa
nueva y cuál deja de ver la anterior. Va en la Fase 5 (RF-20, "Legal y pulido"), como dice el mapa.

## 2026-12-19: pendiente para la Fase 6, Swagger en producción

`swagger.json` documenta los DTOs de la parte interna, así que nombra sus campos (notas, precio, minutos invertidos).
No expone datos, pero sí revela qué guarda el técnico. Pendiente para la Fase 6 (publicación): decidir si Swagger se
desactiva en producción o queda detrás de autenticación. Hoy lo enciende `Swagger:Habilitado`: falso en
`appsettings.json` y verdadero en `appsettings.Development.json`.

## 2026-12-19: cómo se corrige (RF-13)

Una sola ruta, `POST /api/equipos/{id}/correcciones`, y una cosa por vez: el texto de una etapa, un cambio de
componente, o la identificación y la ficha del equipo.

- **Se envía el contenido completo**, como debe quedar, y la corrección guarda solo los campos que cambian (versión
  anterior y nueva). Así no hay ambigüedad entre "no lo envié" y "lo dejé vacío". Si nada cambia, responde 400.
- **El historial muestra la versión vigente:** las versiones nuevas de las correcciones se aplican en orden sobre el
  registro original, que no cambia nunca. Las etapas y los cambios corregidos van marcados.
- **Fechas de las etapas:** sí se corrigen, con motivo (pedido del dueño: si un servicio se registra días después y la
  fecha queda mal, el historial no puede quedarse con una fecha falsa). La fecha nueva no puede ser futura ni quedar antes
  de la etapa anterior o después de la siguiente (400). Vacía, se conserva. La línea de vida se ordena por la fecha
  vigente, que calcula la función `vitae_fecha_vigente` de PostgreSQL: la de Ingreso fecha al servicio y la de
  Tratamiento a sus cambios de componente.
- **No se corrigen:** la clase, el campo de la ficha y los equipos de origen o destino de un cambio; ni el alta, la
  confirmación, el rechazo, la baja u otra corrección. PostgreSQL exige que una corrección de
  evento apunte a un servicio o a un cambio de componente de su mismo equipo. Corregir un cambio no toca la ficha: si
  quedó mal, se corrige aparte.
- **Estados:** se corrigen los equipos activos y los dados de baja. Uno pendiente se corrige al confirmarlo; uno
  rechazado, no.
- **Concurrencia:** toda corrección pasa por el control de concurrencia del equipo, así que de dos a la vez la segunda
  recibe 409 en lugar de guardar una versión anterior que ya no era la vigente.
- **"Asignado a"** queda en `correccion_dato_personal` y el cliente lo ve en `datosPersonales`. En la confirmación, su
  cambio no queda registrado en ninguna parte (la ficha guarda el valor vigente): es el admin ajustando lo que propuso
  el cliente antes de activar el equipo.
- PostgreSQL guarda las versiones como `jsonb`, que ordena las claves a su manera: se comparan por contenido, no como
  texto.

## 2026-12-20: plan de la Fase 4 (vistas y PDF)

Aprobado por el dueño el 2026-12-20:

- **El frontend vive en el mismo repositorio**, en `web/`, con su propio trabajo en la CI (lint, pruebas y build).
- **Dependencias del frontend:** React, React Router, Vite, TypeScript, Tailwind 4 con `@tailwindcss/vite`,
  lucide-react, Vitest, Testing Library (react y user-event), jsdom y oxlint; `@playwright/test` como dependencia de
  desarrollo para las capturas y la prueba de punta a punta. Sin librería de animación: el movimiento va en CSS. El
  dueño pidió confirmar en npm que cada versión fuera estable y tuviera al menos dos semanas publicada; quedaron
  fijadas (sin `^`): react y react-dom 19.3.1, react-router 8.5.3, vite 8.4.1, @vitejs/plugin-react 6.3.1,
  typescript 7.0.2, tailwindcss y @tailwindcss/vite 4.3.5, lucide-react 1.88.0, vitest 5.1.2,
  @testing-library/react 16.3.3, @testing-library/user-event 14.6.14, jsdom 31.0.1, oxlint 1.96.0,
  @playwright/test 1.65.2, @types/react 19.3.3 y @types/react-dom 19.3.0. Todas MIT, salvo TypeScript y Playwright
  (Apache-2.0) y lucide (ISC).
- **PDF con SkiaSharp** (`SKDocument.CreatePdf`), que ya es dependencia y es MIT. Se descartaron PDFsharp y MigraDoc,
  que desde la 6.5 son AGPL-3.0, y QuestPDF, cuya licencia comunitaria depende de los ingresos de quien la usa. Las
  fuentes van en el repositorio como TTF con licencia OFL: Instrument Sans e IBM Plex Mono.
- **PdfPig** (Apache-2.0) solo en el proyecto de pruebas, para extraer el texto de los PDF y comprobar que no lleven
  nada de la parte interna.
- **Orden de servicio:** tres copias en papel blanco para no gastar tinta, distinguidas por una franja delgada de color
  y el texto "Copia: cliente", "Copia: técnico" y "Copia: archivo". Se puede imprimir solo la copia del cliente o las
  tres. N.º en rojo, sello EN REVISIÓN (borde simple) o ENTREGADO (borde doble), dos espacios de firma y sin precio.
  La descargan el admin y el cliente.
- **En desarrollo, Vite reenvía `/api`** a la API, así el navegador ve un solo origen. Aun así la API trae una
  política CORS limitada a `App:UrlFrontend`, lista para la Fase 6.
- **Versiones:** si la fase se alarga, no se salta a 0.5.0. Se publica `v0.4.0-beta.1` con los bloques 1 a 4 y
  `v0.4.0` al cerrar, para que la versión siga coincidiendo con la fase.

## 2026-12-20: el refresh token va en una cookie HttpOnly (cambio incompatible)

> En parte reemplazada: presentar un token de una sesión ya cerrada no cuenta como robo. Ver [la renovación de la sesión es atómica y perdona unos segundos](#2026-12-21-la-renovación-de-la-sesión-es-atómica-y-perdona-unos-segundos).

Con un frontend en el navegador, guardar el refresh en `localStorage` lo deja al alcance de cualquier script que se
cuele en la página. Ahora:

- **El token de acceso vive solo en memoria** del frontend (dura 15 minutos y se pierde al recargar).
- **El refresh va en la cookie `vitae_sesion`:** HttpOnly (el JavaScript no la lee), Secure (solo por https),
  SameSite=Strict (no viaja en peticiones que nacen en otro sitio) y con ruta `/api/auth` (no viaja con el resto de
  la API). Al recargar, el frontend pide `POST /api/auth/refresh` y recupera la sesión.
- **Sin el prefijo `__Secure-`** en el nombre: los navegadores tratan `http://localhost` como seguro para las cookies
  Secure, pero no hay garantía de que todos acepten el prefijo ahí. Los atributos son los mismos.
- **CSRF:** SameSite=Strict impide que otro sitio dispare la renovación con la cookie; además, refresh y logout solo
  devuelven un token en el cuerpo, que otro origen no puede leer por CORS.
- **Cierre de sesión:** `POST /api/auth/logout` revoca ese refresh (motivo `cierre_de_sesion`) y borra la cookie.
  Responde 204 siempre, para no revelar si la sesión existía. El token de acceso sigue valiendo hasta que vence; es el
  costo de no consultar una lista negra en cada petición, y la consulta de vigencia del usuario ya corta a los
  desactivados.
- **Si un refresh cerrado se vuelve a presentar**, cuenta como reuso: se revocan todas las sesiones del usuario, como
  con uno ya rotado.

## 2026-12-20: https en la red local para probar desde un celular

El criterio de salida de la Fase 4 pide escanear el QR con el celular. El celular no abre `localhost`, y una cookie
Secure no se guarda por http en una IP de la red. Se resuelve solo en desarrollo:

- **mkcert** (BSD-3-Clause, herramienta del computador, no dependencia del proyecto) crea una autoridad local y un
  certificado para `localhost` y la IP de la red. Lo genera `scripts/certificado-local.mjs` en `.certs/`, que está en
  `.gitignore`.
- **`docker-compose.red-local.yml`** se suma al compose normal: la API escucha además por https en el puerto 8443,
  publicado solo en esa IP, y `App__UrlFrontend` apunta a la dirección del frontend en la red, así el QR y los enlaces
  de invitación abren en el celular. El compose normal sigue publicando solo en `127.0.0.1`.
- El servidor de Vite usará el mismo certificado (bloque 3 de la fase).
- La guía para instalar la autoridad en Android y en iPhone está en `docs/probar-desde-el-celular.md`. La llave de la
  autoridad (`rootCA-key.pem`) nunca sale del computador.

## 2026-12-20: informes en PDF con SkiaSharp

`GET /api/equipos/{id}/historial.pdf` y `GET /api/servicios/{id}/orden.pdf`, en la carpeta `Informes` (el componente
"Informes, servicio de PDF" del C4).

- **Maquetación propia.** SkiaSharp dibuja el PDF pero no reparte texto en líneas ni en páginas. `MaquetaPdf` lo hace:
  parte por palabras (y por caracteres una palabra más ancha que la hoja), pasa de página cuando algo no cabe, no deja
  un título solo al pie y dibuja el encabezado y el pie al final, cuando ya sabe el total de páginas. Hoja carta, la
  habitual en Colombia, con márgenes de 19 mm.
- **Fuentes.** TTF estáticos de los repositorios oficiales: Instrument Sans Regular y SemiBold, e IBM Plex Mono Medium
  (unos 350 KB dentro del ensamblado). SkiaSharp las incrusta enteras aunque las nombre como subconjunto, así que cada
  PDF pesa unos 175 KB. Lo que las fuentes no tienen (emojis, otros alfabetos) sale como "?"; el español está completo.
- **Fechas en hora de Colombia** con desfase fijo de UTC−5 (sin horario de verano desde 1993) y meses escritos a mano:
  el resultado no depende de la base de zonas horarias ni de la cultura del contenedor.
- **Qué no llevan.** La parte interna, nunca, tampoco cuando los descarga el admin: se arman solo con los DTO del
  historial. Tampoco "asignado a" ni nombres de personas (dicen "el técnico" o "el cliente"), ni las imágenes de las
  evidencias: el documento circula impreso o por correo (Ley 1581, circulación restringida). Todo eso está en la app y
  el historial enlaza a la ficha.
- **Sellos derechos.** Girados parecían más de sello, pero su texto se extraía letra por letra y al revés: así lo
  recibirían un lector de pantalla y quien copie el texto.
- **Accesibilidad.** El texto es real (se selecciona, se busca y se extrae con su mapa Unicode) y el orden de lectura
  sigue el visual, pero el PDF no va etiquetado (PDF/UA): SkiaSharp 4.159 no expone el árbol de estructura. La misma
  información está en HTML accesible en la app. Si algún cliente lo exige, se revisa.
- **Copias de la orden.** Papel blanco con una franja dentro del área imprimible (a sangre se perdería en muchas
  impresoras): azul Vitae para el cliente, y dos tokens nuevos para el técnico (`#8F6A00`, 4,97:1 sobre blanco) y el
  archivo (`#A3346B`, 6,44:1). Reemplazan al papel amarillo y rosado, que gastaba tinta. La franja no es la única
  señal: cada página dice "Copia: cliente", "técnico" o "archivo".
- **Cambios de componente.** En el historial aparecen una sola vez, como eventos de la línea de vida (el Tratamiento
  dice cuántos hubo); en la orden van dentro del Tratamiento. Una corrección muestra su motivo y, por campo, cómo estaba
  y cómo quedó; los campos que no cambiaron no se listan.
- **Cómo se prueba.** PdfPig extrae el texto en las pruebas; el recorrido de rutas busca los centinelas de la parte
  interna también dentro de los PDF, y una prueba de control comprueba que el detector sí los ve dentro de uno.

## 2026-12-20: la orden de servicio identifica a las dos partes

Pedido del dueño: la orden la firman el técnico y el cliente, así que debe decir quiénes son.

- **El técnico**, arriba: nombre comercial, teléfono, correo y NIT/RUT opcional, desde `App:Tecnico:*` (variables
  `App__Tecnico__NombreComercial`, `__Telefono`, `__Correo` y `__Nit`). No van en el código ni en el repositorio: solo
  `appsettings.Development.json` trae valores, ficticios. Fuera de Development los tres primeros son obligatorios y se
  validan al arrancar, como `App:UrlFrontend`: sin ellos, la orden no diría quién presta el servicio.
- **El cliente**: el nombre de la empresa, también si es persona natural. Es la otra parte del documento y lo firma.
- **Las personas siguen fuera**: ni quién registró cada etapa ni "asignado a". El historial no cambia.
- "Vitae Tech" pasa del encabezado al pie ("Generada con Vitae Tech"): el documento es del técnico.
- Teléfono y correo van en una línea para que una orden completa siga cabiendo en una hoja por copia.

## 2026-12-20: base del frontend

Bloque 3 de la Fase 4, en `web/`. Lo que no se ve en el código a simple vista:

- **Dependencias.** Las aprobadas, fijadas sin `^`. `@testing-library/dom` 10.4.2 entra sola como dependencia par de
  Testing Library (no se lista aparte). Sin `@types/node`: por eso `vite.config.js` es JavaScript y no TypeScript.
  `@playwright/test` se instala cuando se use, para las capturas y la prueba de punta a punta. Node 24 LTS en la CI;
  react-router y jsdom piden `^22.22.2 || ^24.15.0 || >=26`.
- **Sesión.** El token de acceso vive en una variable del cliente de la API y se recupera al recargar con
  `POST /api/auth/refresh`. La API rota el refresh sin margen y trata un refresh repetido como robo (revoca todas las
  sesiones). Por eso nunca hay dos renovaciones a la vez:
  - en una pestaña, las peticiones comparten la que esté en curso (también las dos del modo estricto de React);
  - entre pestañas, se turnan con un candado de Web Locks (`vitae-sesion`), así cada una manda la cookie que dejó la
    anterior;
  - el cierre de sesión usa el mismo candado, para no cerrar una cookie que otra pestaña acaba de rotar.
- **Reloj.** El vencimiento del token se mide con la cabecera `Date` del servidor: un celular con la hora corrida no
  renueva antes de cada petición ni usa un token vencido.
- **Regreso después de iniciar sesión.** Una ruta que pide sesión manda a `/entrar?volver=…`, y al entrar se vuelve ahí.
  `volver` solo acepta rutas de esta aplicación (nada de `//otro-sitio`, `https:` ni `javascript:`). Si el destino es
  la ficha de un equipo, la página dice cuál ("Inicia sesión para ver el equipo VT-…"): es el camino del QR.
- **Enlace de invitación.** El token se lee del fragmento (`#token=`), que nunca llega al servidor, y se quita de la
  dirección apenas se lee: no queda en el historial del navegador ni en una captura.
- **Tokens y temas.** La paleta de CLAUDE.md va en variables CSS, y encima, tokens semánticos por tema (`fondo`,
  `panel`, `texto`, `secundario`, `borde`, `acento`, `sobre-acento`, `bios-*`). Se quitó la paleta por defecto de
  Tailwind: no existe `bg-red-500` ni otro color fuera de los tokens. El oscuro es el tema de siempre; el claro queda
  guardado en el navegador. `public/tema.js` lo aplica antes de pintar, como archivo y no como script en línea, para que
  la política de contenido de la Fase 6 pueda prohibir los scripts en línea.
- **Fuentes.** woff2 recortados al latín: Instrument Sans variable (400 a 700) y VT323, con fonttools desde sus TTF
  oficiales; IBM Plex Mono Medium es el recorte que publica IBM, sin tocar, porque "Plex" es un nombre reservado de su
  licencia OFL. Pesan 30, 18 y 18 KB. Solo se precarga Instrument Sans.
- **Capa C.** El recuadro azul con VT323 aparece en la carga, sin conexión, error del sistema, página que no existe y
  estados vacíos. Si falla el sistema mientras se envía un formulario (sin conexión al iniciar sesión, por ejemplo), el
  recuadro aparece compacto encima del formulario, no dentro de sus campos, y lo escrito se conserva. Los errores de
  validación y de credenciales van en la base: icono, texto y borde, ligados al campo y anunciados.
- **Reglas de diseño con prueba.** `src/diseno.test.ts` falla si un componente usa un color suelto o una clase de
  color arbitraria, si la capa C sale de `src/arranque`, si el rojo del consecutivo entra a la aplicación, si algo usa
  `transition: all` o si una animación no tiene su versión con movimiento reducido.
- **Movimiento.** Solo dos animaciones: el cursor de bloque de la pantalla de carga (el único movimiento que nadie
  dispara, quieto con movimiento reducido) y el icono que gira en un botón que espera respuesta (también quieto; el
  texto del botón cambia a "Iniciando sesión…"). La carga aparece después de 300 ms, para que no parpadee si la
  respuesta llega antes.

## 2026-12-20: ajustes del bloque 3 tras la revisión del dueño

- **Al iniciar, cada falla con su pantalla.** El dueño vio "El sistema tuvo un error" al abrir la app. La causa: su
  contenedor de la API era anterior al bloque 1 y respondía 415 a `POST /api/auth/refresh` sin cuerpo. Eso sigue
  siendo un error del sistema (la API no responde lo esperado), pero de paso apareció un caso real mal clasificado:
  con la API caída, el proxy de Vite responde 502 y la app mostraba el error genérico. Ahora 502, 503 y 504 (los
  responde un intermediario cuando la API no contesta; la API nunca los usa) cuentan como "sin conexión", igual que
  un fetch sin respuesta. Un 401 al renovar va directo a iniciar sesión, y un 500 sigue siendo error del sistema. Hay
  prueba de cada caso al iniciar.
- **El recuadro de arranque es un panel compacto y centrado,** del alto de su contenido. Antes el azul se estiraba hasta
  el final de la pantalla (el contenedor flex no centraba en vertical) y parecía que no había cargado. Se comparó con
  la pantalla completa en azul, con capturas: se eligió el panel porque es la misma pieza que aparece dentro de otras
  páginas (estados vacíos, el error al enviar un formulario) y porque la carga a pantalla completa destellaría en azul
  en cada arranque, sobre todo en el tema claro.
- **Node 24 LTS fijado:** `web/.nvmrc` (24), `engines` en `^24.15.0` y `engine-strict=true` en `web/.npmrc`, así
  npm se niega a instalar con otra versión.
- **`@testing-library/dom` 10.4.2 fijada** en `package.json`, a pedido del dueño. **`@playwright/test` 1.65.2**
  instalada (aprobada en el plan) para tomar las capturas a 375 px, con el Chrome del sistema (`channel: 'chrome'`),
  sin descargar navegadores.
- **Acciones de la CI alineadas:** `actions/checkout@v7` en los dos trabajos, `actions/setup-node@v7` y
  `actions/setup-dotnet@v6` (la última versión mayor que existe; no hay v7). Todas corren sobre Node 24.

## 2026-12-20: consulta en el frontend (bloque 4 de la Fase 4)

- **Buscar por código en la API, no en el navegador.** La lista llega por páginas, así que filtrar en el frontend solo
  buscaría en la página cargada. Se agregó `?buscar=` a `GET /api/equipos` (contiene, sin distinguir mayúsculas,
  máximo 100 caracteres) en lugar de una ruta nueva. El aislamiento sigue solo en los filtros globales: hay prueba de
  que un cliente no encuentra un equipo de otra empresa aunque escriba su código completo. Los comodines de LIKE (`%`, `_`) se buscan como texto.
- **Los archivos protegidos nunca van por su URL.** Foto, evidencias, etiqueta y PDF piden token; un `<img src>` o
  un enlace directo los pediría sin él. El frontend los descarga con `pedirArchivo` (la misma sesión y la misma
  renovación única que el resto) y los muestra con una URL `blob:` que se libera al cambiar de página. Las
  evidencias se traen solo cuando se pide verlas o descargarlas. El nombre del archivo sale de `Content-Disposition`,
  sin carpetas.
- **Etapas: solo el servicio en curso las despliega.** Los servicios entregados quedan plegados con un botón "Ver
  etapas y evidencias" (`aria-expanded`), para que el cliente pueda revisar un servicio cerrado sin que la línea de
  vida se vuelva una lista de etapas. La línea de vida va del más antiguo al más reciente, como el PDF, y pide hasta
  100 eventos por página con un botón para traer más.
- **La ficha dice lo mismo que el PDF.** Fechas en hora de Colombia (UTC−5 fijo, sin depender de la zona del
  celular), N.º de orden con seis cifras, "Lo registró el técnico/el cliente" y los mismos nombres de campos.
- **"Asignado a" sí aparece en la app.** Es un dato personal (Ley 1581): no va en las versiones ni en los PDF, pero la
  API lo entrega a los usuarios de la empresa dueña del equipo, que es su finalidad. La corrección de ese dato también
  se muestra en la app (el PDF remite a ella).
- **La ficha nunca pide la parte interna.** Prueba con centinelas: aunque la respuesta trajera notas, precio o minutos,
  la ficha solo pinta los campos que conoce y no llama a ninguna ruta `/interno`, ni para el cliente ni para el
  admin. La vista interna del técnico llega en el bloque 5.
- **Capa C dentro de las páginas.** Carga, sin conexión, error del sistema, equipo no encontrado y estados vacíos usan
  el recuadro de arranque; los datos de la ficha y la línea de vida van en la base. Los sellos y el papel siguen solo
  en los PDF.
- **Aprobado por el dueño al revisar el bloque 4:** la búsqueda en la API, "asignado a" visible en la app para la
  empresa dueña y el botón "Ver etapas y evidencias" en los servicios entregados. Los cinco ajustes visuales que pidió
  quedan anotados en CLAUDE.md para la crítica del bloque 6.

## 2026-12-20: plan del bloque 5 (trabajo del técnico) y bloque 5b

Aprobado por el dueño:

- **Bloque 5**, todo desde la app y sin cambios previstos en la API ni dependencias nuevas:
  - cola de revisión: confirmar un equipo pendiente (abre su primer servicio) o rechazarlo con motivo;
  - alta de un equipo con su ficha técnica, por el técnico (queda activo) y por el cliente (RF-07, queda pendiente);
  - desde la ficha: abrir un servicio y registrar la etapa que sigue, cada una en su página (Diagnóstico,
    Tratamiento con sus cambios de componente y "Registrar entrega");
  - subir evidencias y la foto del equipo;
  - parte interna (notas, precio y minutos) en la ficha, solo para el admin;
  - imprimir la orden de servicio (copia del cliente o las tres) y dar de baja con motivo;
  - borrador de cada formulario guardado en la pestaña (`sessionStorage`), para no perder lo escrito si el celular
    recarga.
- **Bloque 5b**, en esta misma fase y después del 5: correcciones con motivo y administración de empresas, usuarios
  e invitaciones. No van a la Fase 5, que es legal y pulido.
- **`v0.4.0-beta.1` al terminar el bloque 5**, en lugar de después del 4. El dueño dio el OK para el tag.
- **Criterio de salida 1 cumplido:** el QR de la etiqueta abre la ficha en un celular real (ver "Dónde quedamos" en
  CLAUDE.md).


## 2026-12-20: trabajo del técnico en el frontend (bloque 5 de la Fase 4)

- **Mensajes de validación de la API en español (no estaba en el plan).** Al probar los formularios contra la API
  real, los errores de `[Required]`, `[StringLength]` y `[Range]` salían en inglés y llegaban tal cual a la persona.
  Se tradujeron en un solo lugar (`Validacion/MensajesEnEspanol.cs`, un proveedor de metadatos de MVC) en vez de
  escribir un mensaje en cada atributo; los mensajes propios de cada campo se respetan. Tres pruebas lo cubren.
- **Cada acción en su página.** Confirmar, rechazar, dar de baja, abrir servicio, cada etapa, evidencia, foto y parte
  interna tienen su ruta bajo `/equipos/:codigo/…`, sin ventanas emergentes: en el celular se navegan igual, el botón
  atrás funciona y el foco va al título. Al terminar, la ficha muestra un aviso con lo que se hizo.
- **Las páginas del técnico no existen para el cliente.** Responden "Esta página no existe" sin pedir nada a la API,
  igual que un recurso de otra empresa responde 404 y no 403. La API sigue siendo la que protege; esto solo evita
  mostrar formularios que fallarían.
- **Parte interna en la ficha, con una sola petición.** El técnico pide `GET /api/equipos/{id}/interno` una vez y la
  línea de vida la muestra en un recuadro con borde punteado "Parte interna. Solo la ves tú." en cada servicio (y en
  otro evento solo si ya tiene una). Editar abre su página con las versiones anteriores y pide el motivo del cambio.
  La prueba de centinelas cubre ahora los dos roles: el cliente nunca llama a `/interno` y el técnico ve lo interno
  solo dentro del recuadro.
- **El servicio en curso se busca desde el final del historial.** Es el último servicio, así que se pide la última
  página (y la anterior). Lo usan el panel de acciones de la ficha y la página de la etapa.
- **Imprimir la orden en una pestaña nueva.** La pestaña se abre dentro del clic (si no, el navegador la bloquea) y
  recibe el PDF con URL `blob:` cuando llega. Sin visor de PDF (`navigator.pdfViewerEnabled` falso, como en Chrome
  para Android) el PDF se descarga.
- **Borrador por persona.** La clave lleva el id del usuario (`vitae-borrador:{usuario}:{formulario}`), solo se
  recuperan los campos que el formulario conoce y todos se borran al cerrar sesión: en un computador compartido nadie
  ve lo que escribió otro. Los archivos no se guardan en el borrador.
- **Alta en tres pasos también en escritorio.** Identificación, ficha técnica y más datos (todo opcional). Un error
  de la API lleva al paso que tiene el campo. Con una sola empresa, el cliente no tiene que elegirla. "Lo que busca el
  cliente" solo aparece para el técnico, porque la API solo se lo acepta a él.
- **Pendiente para el bloque 6:** al cerrar sesión desde una página que no es la lista, el inicio de sesión guarda
  esa página para volver a ella (`?volver=`), igual que cuando la sesión vence. No es un riesgo (la otra persona
  vería "no encontrado"), pero se revisará en la crítica.

## 2026-12-20: plan del bloque 5b (correcciones y administración)

Aprobado por el dueño, sin cambios previstos en la API ni dependencias nuevas:

- **Correcciones, solo el técnico, cada una en su página y con motivo:** datos del equipo (identificación y ficha, con
  los mismos pasos del alta), el texto y la fecha de una etapa registrada, y un cambio de componente (componente, lo
  que había y lo que quedó). Antes de enviar, un paso "Revisa la corrección" muestra solo lo que cambia; si nada
  cambia, no se envía.
- **Resaltar lo que cambió**, palabra por palabra y sin librerías, en la línea de vida y en la revisión previa: lo
  que sale tachado y lo que entra subrayado, con texto para lectores de pantalla y sin rojo. Si casi todo cambió, se
  muestran los dos textos sin marcas.
- **Administración** en un menú solo del técnico: empresas (crear, editar, desactivar y reactivar), usuarios (crear,
  editar, desactivar y reactivar), membresías e invitaciones. El enlace de invitación se muestra una vez, con su
  vencimiento y un botón para copiarlo, y nunca se guarda en el navegador.
- **La app solo crea clientes** (un segundo técnico se crea por Swagger) y **las contraseñas siempre se definen con el
  enlace de invitación**, que también sirve para quien olvidó la suya. La app no ofrece poner una contraseña.
- **"Ajustar los datos antes de confirmar"** en la confirmación de un equipo pendiente: la API solo deja corregir un
  pendiente al confirmarlo, y así el ajuste no aparece como una corrección en la línea de vida del cliente.

Cómo quedó (2026-12-21):

- **Comparación propia, sin dependencias.** `utilidades/diferencias.ts` compara por palabras con la subsecuencia
  común más larga. No marca nada si los textos son iguales, si uno está vacío, si menos del 30 % de las palabras
  coincide, o si la comparación pasaría de un millón de celdas (textos enormes): en esos casos se ven los dos textos
  completos. Los espacios al final de una palabra quedan fuera de la marca.
- **Las piezas del alta se comparten.** Los pasos (`FormularioPorPasos`, `usePasos`) y los campos del equipo
  (`CamposDelEquipo`, `datosDelEquipo`) son los mismos en el alta, en la corrección de los datos y en "Ajustar y
  confirmar". La corrección envía la identificación o la ficha completas solo si algo de ellas cambió; la otra va en
  `null`.
- **La fecha de una etapa se escribe en hora de Colombia** (`datetime-local`) y viaja en `null` si no se tocó, para
  que la API la conserve.
- **Dos motivos sin confusión.** En el Tratamiento, "Por qué se hizo" es un campo de la etapa y "Motivo de la
  corrección" es el de la corrección; los errores de la API (`Etapa.Motivo` y `Motivo`) llegan cada uno a su campo.
- **El enlace de invitación vive solo en la memoria de la página.** No pasa por el borrador ni por el almacenamiento
  del navegador (hay prueba), y editar los datos de la cuenta no lo borra de la pantalla. Si el navegador no deja
  copiar, el enlace queda seleccionado para copiarlo a mano.

## 2026-12-21: bloque 5c, los requisitos que faltaban (RF-15, RF-16 y RF-18)

El dueño pidió avanzar sin visto bueno entre pasos: lo reversible se decidió por lo más seguro y simple. Confirmó todo lo de
esta sección el 2026-12-21.

- **Último servicio (RF-15):** si hay un servicio abierto, se muestra ese con su fecha de ingreso; si no,
  el último entregado con la fecha de entrega. Las fechas son las vigentes, con sus correcciones.
- **Búsqueda del técnico (RF-16):** si escribe varias palabras, el equipo debe tenerlas todas, cada una
  en cualquiera de sus datos ("lenovo trebol"). También busca por código interno, que hace de serial cuando no hay uno
  visible. Usa la extensión `unaccent`, que viene con PostgreSQL.
- **"Asignado a" solo lo busca el técnico.** Para el cliente la API busca solo por código, aunque escriba otra cosa.
- **Equipos por atender (RF-18).** `atencion=sin_servicio` cuenta solo equipos activos sin servicio abierto, desde la
  última entrega o desde el alta. El cliente también puede usar `atencion` en la API, sobre sus
  propios equipos; no le muestra nada que no vea ya en su lista.
- **Panel:** reemplaza a "Por revisar" en el menú, porque cuatro opciones no caben en un celular de
  360 px. Cada lista muestra hasta cinco equipos y enlaza a la completa.
- **Rendimiento, medido con 5.000 equipos, 25.000 servicios y 100.000 etapas.** La primera versión tardaba 2,9 s en la
  lista y 7,9 s en "sin servicio": EF repetía los filtros por empresa dentro de cada subconsulta. Ahora la vista
  `servicio_resumen` da una fila por servicio, con su propio filtro por empresa, y los últimos servicios de la página se
  piden en una sola consulta aparte. Mediana: lista 39 ms, búsqueda 74 ms, en curso 190 ms, sin servicio 496 ms. Una
  prueba comprueba que el número de consultas no cambia con más equipos. No se agregaron índices: ninguno de los que
  ya existen hacía falta ampliar a esta escala.
- **El paso 1 del alta que una vez no avanzó.** Se repitió el alta más de 150 veces, con red lenta, procesador lento,
  clic lento, Enter y toques dobles. Con un solo toque nunca falló. Con un toque doble en el celular falló siempre: al
  avanzar, "Paso anterior" aparecía en el lugar de "Siguiente" y el segundo toque devolvía al paso 1. Es una causa real
  y quedó corregida con su prueba, pero no se puede asegurar que sea la de aquella vez.

## 2026-12-21: ajustes visuales de la Fase 4

Confirmados por el dueño el 2026-12-21.

- **Ficha en el celular:** el servicio en curso va arriba, con un enlace "Ver el servicio"; la ficha
  técnica, la etiqueta y la foto van plegadas en un solo bloque por debajo de 1024 px. La línea de vida seguía
  del más antiguo al más reciente; el mismo día se invirtió en la app (ver "arreglos del repaso").
- **El servicio en curso sale de `ultimoServicio`**, que ya viene con el equipo: la ficha dejó de recorrer el historial
  para saber si hay uno abierto.
- **"Descargar historial en PDF" es el botón principal solo para el cliente:** para el técnico, lo
  principal es la etapa que sigue.
- **Etiqueta de ejemplo en el inicio de sesión (capa A).** Es la misma que genera la API, con el equipo
  ficticio VT-TREB0001 y un dominio reservado (`vitaetech.example`). Se oculta si aparece el recuadro del sistema, para
  que las capas A y C no compartan pantalla.
- **Imágenes del seed dibujadas con SkiaSharp**, que ya se usa para el PDF: no hay binarios en el repositorio ni fotos
  de nadie, y pasan por el mismo normalizador que las subidas reales.

## 2026-12-21: cierre de la Fase 4

- **Las pruebas de punta a punta usan la API y la base reales**, con los usuarios del seed, en un trabajo aparte de la CI.
  Playwright ya estaba en el proyecto: no se agregó ninguna dependencia.
- **La revisión de accesibilidad es propia y se suma axe-core.** La propia mide contraste, nombres, tamaño de los controles,
  encabezados, teclado, foco y movimiento reducido. El dueño aprobó axe-core el 2026-12-21, solo como dependencia de
  desarrollo: versión 4.14.1, licencia MPL-2.0, fijada sin `^`. No llega a la app publicada. Corre en la CI sobre las mismas
  páginas con las reglas A y AA de WCAG 2.0 y 2.1, y una prueba planta un error para comprobar que lo encuentra. Ninguna de
  las dos reemplaza probar con un lector de pantalla.
- **RF-02 queda parcial y la recuperación por correo pasa a la Fase 6** (decidido por el dueño el 2026-12-21): la Fase 8 queda
  fuera de lo que se sustenta. Mientras tanto, el cliente le pide otro enlace al técnico, y el técnico sigue
  [recuperar-el-acceso-del-tecnico.md](recuperar-el-acceso-del-tecnico.md).
- **Un equipo sin confirmar no tiene PDF** (409). Es la regla de negocio del mapa: pendiente no aparece en el PDF. Se
  aplica también a los rechazados, que nunca se confirmaron (confirmado el 2026-12-21). Uno de baja lo conserva.
- **Una pieza que cambia de equipo queda en los dos historiales** con un solo evento, el del equipo donde se hizo el
  servicio: no se duplica nada. En el otro equipo solo se nombra la pieza y el código, y la corrección se hace desde el
  equipo del servicio (confirmado el 2026-12-21).
- **La lista separa por empresa** las vistas "Todos" y "Por revisar". Las de servicio en curso y sin servicio siguen por
  antigüedad, con el nombre de la empresa en cada equipo.

## 2026-12-21: la renovación de la sesión es atómica y perdona unos segundos

Pedido del dueño tras el repaso de la Fase 4 (hallazgos 1, 3 y 22). Reemplaza, en lo que cambia, "refresh token rotativo con
detección de reuso" y "el refresh token va en una cookie HttpOnly".

**Qué pasaba.** Ocho renovaciones a la vez con el mismo token daban ocho sesiones válidas. Y recargar la página durante una
renovación, sin alcanzar a recibir la cookie nueva, se tomaba como robo y cerraba todas las sesiones de la persona.

**Solución.**

- **Canje atómico en PostgreSQL.** Las renovaciones, el cierre de sesión y las revocaciones de una misma persona hacen fila:
  bloquean su fila de `usuario` (`SELECT … FOR NO KEY UPDATE`) dentro de una transacción. Solo la primera rota el token.
- **Un token tiene un solo sucesor posible.** El token nuevo no es aleatorio: se calcula del anterior con HMAC-SHA512 y una
  clave derivada de `Jwt__Clave`. Sin esa clave, el token viejo no permite calcular el nuevo. Así la API puede repetir una
  respuesta perdida sin guardar ningún token en claro. El índice único del hash es la segunda barrera contra dos sucesores.
- **Margen de 10 segundos.** Repetir un token recién rotado devuelve la misma sesión: el mismo sucesor o, si también se rotó,
  el último de la cadena. No sirve si esa sesión se cerró o si la cuenta se desactivó.
- **Pasado el margen, es un robo**, como antes: se revocan todas las sesiones de la persona.
- **Gastado y revocado no son lo mismo** (pedido del dueño, 2026-12-21). *Gastado* es un token que ya se canjeó por otro
  (`reemplazado_por_id`): si reaparece pasado el margen, alguien tiene una copia, y se cierra todo, también después de un cierre
  anterior. *Revocado* es uno que murió al cerrarse su sesión, sin canjearse: lo presenta un dispositivo que no se ha enterado.
  Solo recibe 401 y vuelve a iniciar sesión. Antes contaba como otro robo: tras uno de verdad, abrir el portátil sacaba a la
  persona del celular donde acababa de entrar.
  - Lo que se acepta: quien robó una cookie que nunca se canjeó y la usa después del cierre no dispara la alarma. Tampoco entra.
- **La app repite una vez** la renovación que no responde en 5 segundos, para que el reintento caiga dentro del margen.

**El riesgo que acepta el margen.** Quien robe la cookie y la use en los 10 segundos siguientes a una renovación legítima
entra a esa misma sesión sin que salte la alarma en ese momento. No obtiene una sesión aparte: él y la persona quedan con el
mismo token. En cuanto uno de los dos renueve (cada 15 minutos de uso) y el otro presente el token viejo pasado el margen, la
API lo detecta y cierra todo. Se acepta porque la cookie es HttpOnly, Secure y SameSite=Strict, y porque la alternativa era
sacar de su cuenta a gente con mala señal.

**Lo que no cubre.** Si la respuesta se pierde y el navegador pasa más de 10 segundos sin lograr repetirla (por ejemplo, el
celular quedó sin señal justo ahí), el siguiente intento cuenta como robo y hay que iniciar sesión de nuevo. Un margen más
largo lo evitaría, a cambio de más tiempo para un ladrón.

Pruebas: ocho renovaciones a la vez, respuesta perdida, reúso tardío, gastado y revocado en `AutenticacionTests`; la recarga en un navegador real
en `web/e2e/sesion.e2e.js`.

## 2026-12-21: arreglos del repaso de la Fase 4

Pedidos por el dueño al leer [repaso-fase-4.md](repaso-fase-4.md). El número entre paréntesis es el del hallazgo.

- **Baja con un servicio abierto (2).** El cliente no puede: 409 con un mensaje que lo remite al técnico. El técnico sí, y
  termina ese servicio en el equipo ya de baja.
- **Alta corta del cliente (4).** El cliente da tipo, marca, modelo, serial si lo encuentra y qué le pasa al equipo. No se le
  acepta la ficha: un dato técnico adivinado es peor que uno pendiente. El técnico completa identificación y ficha al
  confirmar.
  - "Qué le pasa" se guarda en el evento de alta, con las palabras del cliente, y no cambia. El técnico lo recibe como
    propuesta de "lo que busca el cliente" y lo puede ajustar.
  - La base también lo exige: un equipo activo tiene serial o código interno (`CHECK`).
- **Agregar evidencia arriba (5).** Va junto a la etapa que sigue. `ultimoServicio` trae el `id` del servicio, así que la app
  ya no recorre el historial para encontrarlo.
- **Cambio de componente corto (6).** A la vista quedan la clase, qué cambió, lo que había y lo que quedó. Lo demás va en "Más
  datos", con un resumen siempre visible. El cambio empieza como hardware, que es lo más común. El dueño lo confirmó el
  2026-12-21 y pidió dejar Hardware / Software a la vista: escondido, un cambio de software quedaría mal registrado sin que
  nadie lo note, y el historial no se borra.
- **Lo más reciente primero (7).** Solo en la app, con `?orden=reciente`. La API sin ese parámetro y el PDF siguen en orden
  cronológico, que es lo que pide RF-14.
- **Una frase por etapa (8)** para el cliente, junto al nombre de la etapa. El técnico no la ve: ya sabe qué sigue.
- **Límite de altas (9):** 20 por hora y por cliente, configurable (`LimiteIntentos:AltasPorHora`). Confirmado por el dueño el
  2026-12-21, con la condición de decir cuánto falta. El limitador de .NET responde siempre la ventana completa, así que se
  reemplazó en todos los límites por `LimitadorVentana`, que dice el tiempo real. Alcanza para inventariar
  una oficina pequeña y corta el abuso. Solo cuentan los registros válidos; el técnico no tiene límite. El conteo vive en la
  memoria de la API: se reinicia con ella, igual que el del inicio de sesión.
- **Registro rechazado (10).** Muestra el motivo arriba y "Registrarlo de nuevo" copia los datos en un equipo nuevo. El
  rechazado no cambia.
- **Contraseña olvidada (11).** Por ahora, el texto en el inicio de sesión y la guía para el técnico. El correo, en la Fase 6.
- **Cabeceras (12).** `nosniff` en todas las respuestas y `no-store` en las de `/api`. La CSP de la app va en la Fase 6, porque
  depende del servidor que la publique.
- **Número de orden consecutivo para todos los clientes (13): se queda como está.** Comparando dos órdenes propias se deduce
  cuántos servicios hubo en medio. Se acepta: es lo normal en una orden de papel.
- **Demasiadas peticiones (14)** se muestran como espera, con los segundos que faltan, y no como un error del sistema.
- **Enlace de invitación (15):** se vuelve a leer si cambia la dirección.
- **Botones y menú (16, 17 y 18).** Los botones no repiten el nombre que ya está arriba, el menú marca "Equipos" en todo lo que
  cuelga de ahí, y lo que cuesta deshacer lleva borde grueso e icono. Sin rojo, por la regla de la paleta.
- **Vacíos fuera de la capa C (19).** Una búsqueda sin resultados o una lista vacía van en la base. El recuadro azul queda para
  carga, fallas y 404. Cambia la tabla de capas de `CLAUDE.md`.
- **Nombres iguales en la app y en el PDF (20).** Una prueba del frontend lee `TextosPdf.cs` y los compara.
- **Pruebas de los hallazgos (22).** Cada arreglo trae la suya.
- **Menos cosas en pantalla ("Qué quitaría").** Salieron la nota del borrador, la frase sobre la línea de vida, el buscador de
  las listas cortas y el botón "Imprimir las tres copias". De este documento salieron los registros de verificación: qué
  pruebas pasan lo dice la CI.

**Pendientes, sin fecha:**

- Partir `Usuarios.tsx`, `LineaDeVida.tsx` y `EquiposController.cs` cuando toque cambiarlos (21).
- Comparar en la CI los tipos del frontend con `swagger.json` (23).
- Cargar la administración y los formularios solo al abrirlos (24).
- Un índice en este documento y una marca en las decisiones reemplazadas (25).

## 2026-12-21: los tres bocetos y el PDF del historial

El dueño aprobó los tres bocetos de [repaso-fase-4.md](repaso-fase-4.md) y pidió mejorar el PDF del historial, todo para la
`0.4.0`.

- **Recorrido del servicio.** Reemplaza las cajas de etapas. Lo que se escribió en cada etapa sigue en la línea de vida, como
  texto corrido y solo de las etapas registradas: las que faltan se ven en la barra. Cada tramo mide según el largo de su
  palabra, porque con cuatro iguales "Diagnóstico" y "Tratamiento" se tocarían a 375 px. Una prueba en el navegador mide la
  separación.
- **"Lleva N días" solo para el técnico.** Son días del calendario de Colombia. Al cliente le sonaría a demora.
- **Placa plateada en las listas.** La plata deja de ser exclusiva de la etiqueta de activo, pero solo en el código VT de las
  tarjetas. Una prueba falla si aparece en otra parte o si responde al cursor. En el panel el código sigue en texto, como en
  el boceto (reemplazado el 2026-12-23: también lleva la placa).
- **Línea de vida.** El mes se escribe solo cuando cambia, con más espacio encima, y un año nuevo lleva además una línea. Los
  lectores de pantalla reciben siempre la fecha completa, y al abrir el detalle también se ve. En el celular, el detalle usa
  todo el ancho.
- **Resaltado en el PDF.** Es la misma comparación de la app, con los mismos límites: si cambió casi todo, van los dos textos sin
  marcas. El tachado sobresale a los lados: a la altura habitual coincide con el travesaño de un 4 y no se ve.
- **QR del PDF.** La misma dirección de la etiqueta, en trazos y no como imagen. El enlace va debajo, en dos líneas si no cabe.
- **Orden del PDF.** Sigue del más antiguo al más reciente, al revés de la app: un documento se lee desde el principio.

## 2026-12-23: prueba en el celular y último ajuste visual

- **Criterio de salida 2 cumplido.** El dueño hizo en su celular un servicio completo con foto, revisó la vista de Laura, el
  PDF y el QR, y comprobó con Andrés que no se ven equipos de otra empresa. No encontró errores.
- **Panel en tarjetas.** Se leía como un documento, sobre todo en claro. Cada equipo va en su tarjeta y con la placa del código,
  lo que reemplaza la decisión del 2026-12-21 de dejarlo en texto en el panel. Las tres secciones empiezan con su título y la
  cantidad, que en el celular se quedan arriba al bajar.
- **"Por revisar" en el acento.** Es la única sección que espera una decisión del técnico. La primera versión iba rellena y
  parecía un botón: quedó con borde grueso, icono y contador en el acento. Si no hay equipos, es como las otras dos. Cada tarjeta trae "Revisar registro", que abre la ficha: ahí se confirma o se rechaza viendo los datos.
- **"Más de seis meses sin servicio" no lleva botón** (por confirmar). La tarjeta completa abre la ficha, y abrir un servicio
  no es lo que siempre toca.
- **Mismo arreglo en otras pantallas.** En la ficha: datos del equipo, ficha técnica, línea de vida y parte interna. En
  administración: el detalle de empresas y usuarios. Las listas y los formularios ya contrastaban.
- **Un relleno, un significado.** En el panel, los botones rellenos son la acción de cada tarjeta. "Registrar equipo" pasa a
  llevar borde ahí, y sigue siendo el principal en la página Equipos.
- **Encabezado azul.** El dueño comparó dos variantes en capturas y eligió la barra azul con la placa "VT", más el punto de la
  línea de vida de la otra para la sección activa. Comparte el azul con el recuadro del sistema, pero solo el recuadro lleva
  doble borde y texto en VT323. En el celular mide 96 px; antes, 109.
- **VT323 en el nombre de la marca.** Cambia la regla que la dejaba solo para la voz del sistema. La fuente está dibujada en una
  cuadrícula de 40 × 80 milésimas, así que a 25 px cada píxel suyo cae en píxeles exactos de la pantalla.
- **Pie con la versión.** Sale de `web/package.json`, para no escribirla en otro lugar. La barra gris es la del banner. Las
  pantallas del sistema a página completa no lo llevan, como tampoco llevan encabezado. Confirmado por el dueño el
  2026-12-23.
- **Pendiente para la Fase 5: el pie en el tema oscuro.** El gris claro (`#C0C0C0`) brilla demasiado sobre el fondo oscuro. Se
  probará uno más oscuro que conserve el contraste AA. Con el texto en azul Vitae, el límite para 4,5:1 está cerca de `#9D9D9D`;
  más oscuro pide un texto claro.

## 2026-12-26: plan de la Fase 5 y sus seis decisiones

Aprobado por el dueño el 2026-12-26. Se entrega en cuatro tandas, y si una regla no se puede cumplir como quedó escrita, se
para y se pregunta.

| Pregunta | Decisión | Descartado y por qué |
|---|---|---|
| ¿Qué ve la empresa nueva de un equipo trasladado? | Solo el diagnóstico del traslado, la ficha actual y lo que pase después, como dice RF-20 | Una lista de piezas aparte o todo el historial: llevan textos, fotos y nombres de la empresa anterior |
| ¿Qué conserva la empresa anterior? | Nada en la app; el técnico le entrega el PDF de su periodo | Una vista congelada: otra pantalla y otra regla de acceso que puede fallar |
| ¿Y un dato personal dentro de un registro que no se puede cambiar? | Se tacha solo ese fragmento, o se reemplaza la foto, por un único camino que deja constancia | Taparlo en pantalla: el dato seguiría guardado. No tocarlo: difícil de defender ante un reclamo |
| ¿Y quien no acepta el aviso de privacidad? | No entra hasta aceptar; puede leer el aviso, pedir el borrado o salir | Un recordatorio: se usarían sus datos sin autorización guardada |
| ¿Qué puede hacer un visitante de la demo? | Todo, menos subir archivos y tocar usuarios o empresas | Permitir archivos: un desconocido podría mostrar cualquier foto. Solo mirar: no se ve lo principal |
| ¿Cuándo es pública la demo? | En la Fase 6; en la 5 queda lista y probada en local | Publicarla ya: adelanta el hosting y el dominio |

Condiciones del dueño:

- **Traslado.** La app propone en el diagnóstico la lista de componentes cambiados, con tipo y fecha y sin textos libres; el
  técnico la edita o la quita. "Licencias al día" y antivirus no pasan solos: se vuelven a confirmar. El PDF para la empresa
  anterior no nombra a la nueva ni trae nada posterior.
- **Tachado.** Solo el técnico, con motivo y confirmación. La constancia dice quién, cuándo, en qué registro y por qué, nunca el
  texto ni la foto. El fragmento viaja siempre como parámetro y no puede quedar en los registros de la API ni de PostgreSQL,
  tampoco si la operación falla.
- **Autorización.** Se exige a los clientes. Al técnico no, porque es el responsable del tratamiento. La casilla nunca viene
  marcada, y quien no acepta ve cómo pedir el borrado: correo, qué escribir y plazo.
- **La migración que toca el historial** (`EmpresaEnElHistorial`) se ensaya en una copia y espera su OK antes de aplicarse a la
  base de trabajo.

Los textos legales son borradores hasta que los revise una persona calificada. El documento de grado cambia en tres puntos: el
criterio de salida de la fase (demo pública en la 6), una nota en RNF-03 por el tachado y el evento Traslado del diagrama de
clases.

## 2026-12-26: contrato entre la app y la API, pie oscuro e índice (bloque 1 de la Fase 5)

- **Contrato generado, sin dependencias.** `npm run contrato` escribe `web/src/api/contrato.gen.ts` desde `swagger.json` con un
  script propio. Se descartó openapi-typescript por ser una dependencia nueva para unas pocas formas simples. La app conserva
  sus tipos escritos a mano, y `contrato.ts` hace fallar el build si dejan de coincidir. La CI falla si el archivo generado quedó
  viejo. Cierra el hallazgo 23. Lo primero que encontró: la API puede mandar `title: null` en un error y la app no lo sabía.
- **Los objetos opcionales ya salen como opcionales en Swagger** (`UseAllOfToExtendReferenceSchemas`). Antes el documento decía
  que la ficha de un equipo siempre venía.
- **Pie en el tema oscuro:** fondo `#2A2E33` con el gris del banner como texto (7,51:1) y el acento del tema en el foco
  (5,08:1). Un gris que conservara el texto azul tendría que ser `#9D9D9D` o más claro, y seguiría brillando. El tema claro no
  cambia. Confirmado por el dueño con las capturas.
- **Índice y marcas en este documento** (hallazgo 25, versión corta). Descartado partirlo en varios archivos: los enlaces de otros
  documentos se romperían y no se gana nada al buscar.

## 2026-12-26: editar desde una pantalla vieja (bloque 2 de la Fase 5)

**Qué pasaba.** La API comparaba la versión del equipo (`xmin`), pero con la que leía en la misma petición. Servía para dos
peticiones simultáneas, no para un formulario abierto hace una hora: como una corrección envía el contenido completo, devolvía a
su valor viejo lo que otra persona ya había corregido, sin avisar.

- **La versión viaja con los datos y es obligatoria.** Sin ella, 400: si fuera opcional, olvidarla en una página apagaría la
  protección sin que nadie lo notara. Una prueba obliga a declarar, por cada ruta que escribe, si la exige.
- **Quién la exige:** lo que reemplaza o decide sobre lo que se vio (corregir, confirmar, rechazar, dar de baja, foto,
  tratamiento, empresa y usuario). Abrir un servicio, el diagnóstico, la entrega y las evidencias solo agregan: no la piden.
- **Abrir un servicio y cada etapa suben la versión del equipo.** Antes un tratamiento cambiaba la ficha y la versión seguía
  igual.
- **El borrador guarda sus datos de partida y su versión.** Al recuperarlo se envía la versión con la que empezó, no la recién
  cargada: si no, la API no tendría cómo notar el cambio. Un borrador sin versión de un formulario que edita se descarta.
- **Mezcla por campo, no "gana el último".** Lo que la persona no tocó toma el valor nuevo; lo que tocó se queda. Se descartó
  guardar solo, aunque los dos cambios fueran en campos distintos: la persona debe ver qué cambió antes de decidir.
- **El aviso no es un error del sistema.** Va en la base, con borde en el acento, y recibe el foco. No usa el recuadro de arranque.
- **Aceptar una invitación y el ajuste del hash al iniciar sesión** escriben solo sus columnas. Con la versión del usuario, dos
  a la vez habrían dado un 500.
- **La migración `VersionDeEmpresaYUsuario` no cambia tablas.** `xmin` ya existe en PostgreSQL: solo queda en el registro de
  migraciones.
- **La parte interna** ya tenía su versión; ahora muestra la misma comparación. Antes, al recargar, el borrador se perdía de vista.

*Límite conocido:* si lo que cambió no está en el formulario (la foto, algo en la línea de vida), el aviso lo dice en general, sin
decir qué fue.

## 2026-12-26: pruebas con datos propios y sin depender de la velocidad

- **Punta a punta con su propia API y su propia base** (`docker-compose.e2e.yml`, puerto 8090). Las pruebas registran equipos, y en
  Vitae Tech nada se borra: contra la base de desarrollo quedarían para siempre. La base vive en memoria, sin puerto publicado, y
  `npm run e2e` la borra al terminar. En la CI se usa la del mismo trabajo.
- **Seis pruebas de la app fallaban con el computador ocupado.** Ninguna regla fallaba: se vencían los plazos por defecto de Vitest
  (5 s por prueba) y de Testing Library (1 s para que algo aparezca). Peor aún, la prueba vencida seguía escribiendo sobre la
  siguiente. Los plazos pasan a ser un tope para lo que se cuelga: 60 y 15 s. Si todo responde, no se espera de más.
- **La pausa contra el toque doble se prueba con un reloj que mueve la prueba**, no con el de verdad: antes, un computador lento
  podía dejar pasar los 500 ms entre los dos toques.

## 2026-12-26: cada registro es de la empresa que tenía el equipo (bloque 3 de la Fase 5)

Hasta aquí el historial se filtraba por la empresa **actual** del equipo: con un traslado, la nueva habría leído todo lo de la
anterior. Se cierra antes de construir el traslado, sin cambios visibles.

- **`evento` y `adjunto` guardan su `empresa_id`**, que no cambia nunca. Los demás detalles (etapas, cambios, correcciones) lo toman
  de su evento, y la evidencia, de su adjunto: repetir el dato en cada tabla permitiría que se contradijeran.
- **Un cliente ve un registro si pertenece a la empresa del registro y esa empresa sigue teniendo el equipo.** Sin lo segundo, quien
  está en las dos empresas vería también lo de la anterior. La regla vive solo en los filtros de `VitaeDbContext`.
- **Si el equipo vuelve, la empresa recupera lo suyo**, no lo del periodo intermedio.
- **Corregir o documentar un registro de antes de un traslado no lo pasa a la empresa nueva:** la corrección y la evidencia llevan la
  empresa de ese registro. La foto y la corrección de los datos del equipo llevan la actual.
- **La base también lo comprueba**, con dos triggers que se ejecutan al confirmar la transacción. Tiene que ser al final porque la
  corrección se guarda después de su evento. Bloquean la fila del equipo para lectura (`FOR SHARE`): si alguien lo está
  trasladando en ese momento, esperan y comparan con la empresa que quedó.
- **La migración `EmpresaEnElHistorial`** llena la columna con la empresa actual de cada equipo: es la correcta, porque ninguno ha
  podido cambiar de empresa. Se ensaya en una copia, con los conteos y la huella del contenido antes y después, y solo se aplica a
  la base del dueño con su OK.

## 2026-12-26: el traslado (bloque 4 de la Fase 5)

Construye RF-20 con las condiciones del plan. Lo que el plan no decía:

- **Dos tablas para un traslado.** `traslado` tiene el diagnóstico, que lee la empresa nueva. `traslado_reservado` tiene el origen, el
  destino, el motivo y los datos del equipo de ese día, sin "asignado a": sin navegaciones y con un filtro que solo abre el alcance
  Total, como la parte interna. Con todo en una sola tabla, olvidar un campo en una respuesta bastaría para una fuga.
- **El evento es de la empresa que recibe.** Es lo primero que ella ve del equipo. El evento no guarda origen ni destino, así que no
  delata de dónde vino.
- **Los PDF son de una sola empresa, también los que saca el técnico.** En la app sí ve toda la vida del equipo; un documento circula
  y puede terminar en manos de la otra empresa.
- **La excepción de las piezas.** Un cambio que pasó una pieza de un equipo a otro es de los dos. Si el equipo donde se registró se
  va, la empresa que conserva el otro lo sigue viendo, sin el código, el servicio ni el número de orden del que se fue. Lo decide la
  vista `pieza_movida`, dentro del mismo filtro de `VitaeDbContext`.
- **Ninguna fecha cruza el traslado.** Un trabajo hecho para la empresa anterior y anotado después quedaría a nombre de la nueva, que
  lo leería. Por eso se rechaza un servicio con fecha anterior a la llegada, y corregir una fecha para que cruce. **Para el técnico:**
  si falta anotar un trabajo viejo, hay que hacerlo antes de trasladar.
- **La lista propuesta no basta como diagnóstico.** Si el técnico deja solo la lista, la app le pide escribir cómo se entrega.
- **Los nombres de personas** de la empresa anterior no llegan a la nueva: `registradoPor` sale de `EquipoDto`. La app no revisa lo que
  el técnico escribe a mano en el diagnóstico o en la ficha; se lo recuerda junto al campo.

Confirmado por el dueño el 2026-12-26, con dos avisos en la app: en el primer paso del traslado, que los trabajos sin anotar se
registran antes; y al corregir un registro de un periodo anterior, que el PDF para esa empresa no incluirá la corrección. En ese caso
la app tampoco dice que el cliente la verá, porque solo la ve el técnico.

- **Ninguna fecha cruza el traslado**, como quedó arriba.
- El PDF para la empresa anterior se arma como estaba el día del traslado. Si después se corrige uno de sus registros o se le agrega
  una evidencia, ese PDF no lo muestra, porque el plan pide que no traiga nada posterior.
- Si el equipo vuelve, su PDF junta los dos periodos de esa empresa y dice que hay registros de otra.

Ajustes de la prueba del dueño, el mismo día:

- **La empresa nueva no recibe la fecha en que se registró el equipo.** `registradoEn` solo llega a quien puede ver el evento de
  alta, y `enLaEmpresaDesde` dice desde cuándo está en su empresa. Lo mismo en la lista, el panel, el PDF y el filtro "sin servicio
  hace más de seis meses", que para ella cuenta desde la llegada.
- **Sí le llegan** la fecha de compra y la de garantía: son del aparato, y el técnico las revisa al trasladar. También las de la lista de
  componentes cambiados, si el técnico decide dejarla en el diagnóstico.
- **Límite conocido:** el identificador interno del equipo es un UUID v7, que lleva dentro el instante en que se creó. No se muestra,
  pero alguien con conocimientos técnicos podría sacarlo de la respuesta de la API. Quitarlo pide cambiar el identificador de todos
  los equipos. Por confirmar si vale la pena antes de publicar (Fase 6).
- **Formularios por pasos:** el foco va al título del paso al avanzar y, al volver, al control desde el que se salió. La página solo se
  mueve si el título no se ve.

## 2026-12-26: aviso, política y autorización (bloque 5 de la Fase 5)

Construye lo aprobado en el plan. **No se afirma que con esto se cumpla la ley:** los textos dicen que son borradores hasta que los
revise una persona calificada. Lo que el plan no decía:

- **La API es la que no deja pasar.** Un cliente sin autorización vigente recibe 403 en toda ruta con sesión, menos dos: saber quién es
  y autorizar. Una ruta nueva queda cerrada sin hacer nada, porque lo que se declara es la excepción (`[SirveSinAutorizacion]`).
- **Los textos viven en el código y se publican en la base.** Están en `Privacidad/Textos/`. La primera vez que hacen falta, la API guarda
  una versión con los datos del responsable ya puestos, y un trigger impide cambiarla. Así se sabe qué leyó cada persona.
- **Cambiar un texto obliga a decir si se vuelve a pedir la autorización.** Cada edición lleva su huella en `EdicionesPrivacidad.cs`. Si el
  texto cambia y la edición no, la API no publica nada y una prueba falla.
- **Los datos del responsable también cuentan.** Si cambia el nombre o el NIT, es otro responsable y se vuelve a pedir. Si cambia el
  teléfono, el correo o la dirección, se publica otra versión sin pedirla.
- **Lo que declara el técnico no reemplaza a la persona.** Al crear la cuenta marca que ella le permitió usar su nombre y su correo, y queda
  guardado con ese medio. Para entrar tiene que autorizar ella.
- **No se guarda la IP** de quien autoriza: no hace falta y sería otro dato personal.
- **Los datos de ejemplo no traen la autorización puesta:** también en Development los clientes la dan una vez.

Por confirmar: qué se escribe en la política sobre el lugar donde se guardan los datos y el plazo de conservación (los dos dicen
"pendiente"), y si basta el nombre comercial como nombre del responsable.

## 2026-12-26: borrado de datos personales (bloque 6 de la Fase 5)

Construye RF-21 con las condiciones del plan. **Tampoco aquí se afirma que con esto se cumpla la ley.** Lo que el plan no decía:

- **El trigger hace el control y escribe la constancia.** Recibe la solicitud, quién borra y el fragmento como valores de la transacción,
  enviados como parámetros. Repite él mismo el tachado y lo compara: si hay otra diferencia, lo rechaza. Así no hay borrado sin constancia.
- **Las columnas de texto libre ya no tienen un largo máximo en la base.** "[dato personal borrado]" puede ser más largo que lo que reemplaza y
  no cabría. El límite lo sigue poniendo la API al escribir.
- **Se buscan palabras completas, sin distinguir mayúsculas, tildes ni espacios dobles, y desde 3 caracteres.** "Ana" no toca "ventana". A
  cambio, un nombre mal escrito no aparece: la app lo dice.
- **Una columna de texto nueva obliga a decidir.** Una prueba falla si no está en `CamposConTexto` ni en la lista de las que no llevan datos
  personales, con su razón.
- **PostgreSQL escribía datos en sus registros.** Se comprobó: un correo repetido, o cualquier fila que incumpliera una regla, quedaba
  escrita ahí. Los dos `docker-compose` usan ahora `log_error_verbosity=terse`.
- **La API también podía hacerlo** con el registro en su nivel más detallado, que no es el normal: ASP.NET escribe ahí los argumentos de cada
  petición. Los de este bloque ya no dicen su contenido. En los demás, como el inicio de sesión, sigue siendo así: ese nivel no se debe
  activar con datos reales.
- **Borrar algo de un equipo cambia su versión.** Un formulario abierto desde antes recibe el 409 y no puede devolver el dato.
- **El archivo borrado se reemplaza por una imagen fija**, `archivo-borrado.png`. Su huella está en el trigger, que no acepta otra. Se hizo una
  sola vez, con una captura de Chrome, y no se genera al compilar.
- **La cuenta del técnico no se borra desde aquí:** responde por los datos y firma el historial.
- **El motivo se puede corregir mientras la solicitud está abierta.** Es la salida cuando repite el dato que se va a borrar. Reemplazada el
  2026-12-29: el motivo ya no es un texto.

Por confirmar:

- Una solicitud cerrada no se reabre; si falta algo, se registra otra.
- La constancia guarda el identificador del registro. Sirve para repetir los borrados si se restaura una copia.

Para la Fase 6: comprobar que el proveedor de la base no escriba consultas ni filas en sus registros (`log_error_verbosity`,
`log_statement`, `log_min_duration_statement` y `log_parameter_max_length`), y cómo repetir los borrados al restaurar una copia.

## 2026-12-29: contraseñas, política pública y borrado (tanda D1 de la Fase 5)

Pedido del dueño después de probar la tanda C.

- **Contraseñas largas, sin símbolos obligatorios.** Exigir un símbolo termina en "Password1!". Se rechaza lo que alguien probaría primero, y el
  mensaje dice por qué sin repetir la contraseña. La regla está en C# y en TypeScript, y las dos se prueban con el mismo archivo de casos
  (`tests/casos-contrasena.json`). Se revisa al crear o cambiar una contraseña, nunca al iniciar sesión.
- **La lista de claves comunes es propia y corta.** No es una base de contraseñas filtradas: consultar una pide un servicio externo o un archivo
  muy grande. La barra de fuerza dice que es un cálculo aproximado.
- **La app no sabe de quién es la invitación,** así que el nombre y el correo los revisa la API al guardar. Mostrarlos antes le diría a quien
  encuentre el enlace a quién pertenece.
- **Lo que no se muestra se quita al responder, no al guardar.** La versión publicada conserva todo; un trigger impide cambiarla. Si faltan datos,
  la página lo dice.
- **Cómo llegó una solicitud de borrado se elige de una lista.** En la prueba quedó guardado un nombre mal escrito ("Zolia" en vez de "Zoila"), que
  la comprobación no podía reconocer. Sin texto libre, no hay dónde escribirlo.
- **La migración `MedioDeLaSolicitud` borra los motivos escritos.** Reescribe la tabla completa; quitar solo la columna dejaría el texto en el
  archivo de PostgreSQL. No se puede deshacer. Las copias hechas antes, y por un tiempo el registro de transacciones (WAL), todavía lo tienen.
- **Cerrar sin haber borrado nada pide confirmarlo,** en la app y en la API: una solicitud cerrada no se reabre, y la persona creería que sus
  datos ya no están.

Por confirmar:

- Los textos sin marcar solo se avisan para los datos buscados desde que se abrió la página: lo buscado no se guarda, a propósito.
- Los motivos escritos que no nombran un medio pasan a "Por otro medio".

**Preguntas para la persona calificada,** además de las anteriores:

1. ¿Qué datos del responsable es obligatorio publicar? El artículo 13 del Decreto 1377 de 2013 incluye en la política el nombre, el domicilio, la
   dirección, el correo y el teléfono. Hoy la página solo muestra el nombre comercial y el correo, así que **puede faltar algo obligatorio**. Si es así,
   se activa cada dato. Otra opción es que se entreguen a quien los pida por correo, si eso alcanza.
2. ¿Sirve como prueba una autorización que ya no dice de quién era? Al borrar una cuenta se conservan la versión, la fecha y el medio, ligados a
   "Persona eliminada". El artículo 8 del mismo decreto pide conservar la prueba. Si no sirve, hay que decidir qué se guarda, dónde y cuánto tiempo.

## 2026-12-29: diseño de las páginas públicas, los formularios y los PDF (tanda D1 de la Fase 5)

Sigue los dos bocetos que aprobó el dueño, para `/privacidad` y para la autorización.

- **La casilla empieza sin marcar,** aunque en el boceto sale marcada: es una regla del plan, y el silencio no es autorización.
- **El índice muestra las once secciones.** El boceto traía seis; dejar cinco por fuera las escondería.
- **El resumen no reemplaza a la política.** Describe la edición vigente y no sale al abrir una anterior. Una prueba falla si se publica otra
  edición sin haber revisado los resúmenes.
- **Los botones de un formulario se quedan a la vista en computador,** porque la ficha técnica no cabe entera ni en dos columnas. No pasa en el
  último repaso, ni al rechazar o dar de baja: ahí se lee antes de aceptar. En el celular siguen al final del formulario.
- **Los PDF llevan la placa "VT" y el nombre en VT323.** Amplía la regla de la identidad: esa letra era solo de la pantalla.
- **El sello EN REVISIÓN pasa a EN CURSO,** el estado que muestra la app. "En revisión" se confundía con un equipo por revisar.
- **El código de ejemplo es `VT-EJEMPLO1`.** Lleva una O y un 1, que los códigos de verdad no usan: ninguno puede llegar a ser ese.

Ajustes del mismo día, después de que el dueño probara y aprobara la tanda:

- **La ayuda de un campo va debajo de la caja,** en todos los formularios y ligada con `aria-describedby`. Encima, dejaba un hueco en el campo de
  al lado. El error va después de la ayuda.
- **La fuerza de la contraseña tiene color propio** (tokens `--fuerza-1` a `--fuerza-3`, y el acento en el último nivel), con al menos 3:1 contra la
  tarjeta en los dos temas. Sin rojo, porque una contraseña débil no es un error. Si la API la rechaza por el nombre, la barra baja al primer nivel.
- **Una sección de la política se marca cuando su título llega a dos quintos de la pantalla,** no cuando ya está arriba. En la última pantalla esa
  línea baja, porque las últimas secciones no alcanzan a subir. La que se elige en el índice queda marcada hasta que la persona se mueva.
- **Buscar solo una parte del nombre avisa, pero no lo impide:** a veces el texto solo dice el nombre de pila. Tampoco se obliga a buscar antes de
  borrar la cuenta; se recomienda, porque después la app ya no sabe qué buscar.
- **Los botones fijos son solo para ventanas de 1024 px de ancho y 640 px de alto o más.** En una más pequeña taparían los campos.

La migración `MedioDeLaSolicitud` se aplicó a la base de desarrollo el mismo día, con una copia restaurada y comprobada, un ensayo y los conteos
iguales: solo cambió el motivo de las tres solicitudes. El nombre mal escrito ya no está en ningún texto de la base. Siguen teniéndolo las copias
de seguridad del 2026-12-29 y, hasta que PostgreSQL lo recicle, el registro de transacciones (WAL).

La ficha en la app también repetía "Diagnóstico", como etapa y como etiqueta. Se quitó con el OK del dueño, para que diga lo mismo que el PDF.

Las capturas del README se rehicieron al cerrar la D2, con datos de ejemplo y el diseño nuevo.

## 2026-12-29: demo que se reinicia sola y carga por partes (tanda D2 de la Fase 5)

El dueño aprobó el plan con seis condiciones. Cómo quedó cada una:

- **La entrada sin contraseña solo existe en modo demo.** En modo normal la ruta no se registra y responde 404. Para que fuera un 404 de verdad hubo
  que cambiar algo general: una dirección inexistente respondía 401 a quien no tenía sesión, porque toda ruta la pide.
- **Apagada por defecto, y sin arranque ante la duda.** Tampoco arranca si hay opciones de la demo y no está activada.
- **Límites:** 240 peticiones por minuto y 40 registros por visitante, y 300 registros entre todos por reinicio. Lo que no se guarda no gasta cupo.
- **Aviso fijo** en todas las páginas: otros ven lo escrito y a qué hora se borra.
- **Reinicio con gente adentro:** las peticiones esperan cerca de un segundo; la sesión se cierra y la entrada lo explica.
- **Las barreras se probaron contra una copia restaurada,** quitándolas una por una. La huella de todas las tablas no cambió en ningún paso.

Otras decisiones:

- **Servidor de PostgreSQL propio.** El plan decía "otro usuario sin permiso para conectarse a la real", pero en PostgreSQL cualquier usuario
  puede conectarse a cualquier base mientras no se le quite ese permiso. Otro servidor, en otra red, no depende de acordarse.
- **La demo inicia sesión por el camino normal,** con una contraseña al azar por reinicio. Así la autenticación no tiene un camino que se la salte, y las
  contraseñas del seed, que son públicas, no abren nada.
- **Cada ruta que escribe dice qué pasa en la demo** (`[EnDemo]`). Si a una le falta, queda bloqueada y falla una prueba.
- **La app de la demo es otra compilación** (`--mode demo`): la normal no lleva ni el aviso ni la entrada.
- **`TRUNCATE` prohibido en toda base que no sea la demo.** Los triggers del historial no lo cubrían.
- **La letra del recorrido de un servicio depende del ancho de su tarjeta,** no del de la pantalla: a 1024 px "Entrega" se salía. La revisión AA ahora
  mide a 375, 768, 1024 y 1440 px; antes, a 375 y 1280.
- **La versión pasa a `0.5.0`.** Se publica el 2026-12-29, con el OK del dueño, en un solo pull request con las cinco ramas de la fase.

Por confirmar:

- Los números de los límites, cuando haya visitantes de verdad.
- Los cupos por visitante usan la IP. En local, y detrás de un proxy hasta la Fase 6 (`ForwardedHeaders`), todos llegan con la misma y comparten el
  cupo de uno.
- La demo admite una sola instancia de la API: la espera y los cupos viven en memoria.
- Un visitante puede escribir algo ofensivo y otros lo verán hasta el reinicio. El riesgo se acepta por ahora; bajar los minutos lo reduce.

### Ajustes de la prueba del dueño (2026-12-29)

- **Calendario propio, sin librería.** El del navegador muestra la fecha en el idioma del equipo: en uno en inglés, 03/05 es 5 de marzo. Con las
  piezas que ya trae el navegador (`<dialog>` se encarga del foco y de Escape) son unos 3 kB comprimidos, y no hay que mantener al día
  una dependencia. En una pantalla táctil se conserva el del teléfono, que es mejor con el dedo. Una prueba de diseño impide usar
  `type="date"` fuera de `CampoFecha`.
- **Lo mal escrito no se borra.** Se queda en el campo y el error dice qué pasa. El año va siempre con cuatro cifras: "26" se presta a dudas.
- **La hora sigue siendo el campo del navegador.** Solo se pide al corregir una etapa, y el pedido era sobre las fechas.
- **La etiqueta de la entrada sale de la API** (`GET /api/demo/etiqueta`, solo en modo demo y sin sesión), con la misma función que las demás. Es
  siempre de un equipo ficticio que ven los dos papeles.
- **Las pruebas desde el celular pasan a la Fase 6** (lo decidió el dueño): con un dominio de verdad no hacen falta ni la regla del firewall ni el
  certificado propio. Quedan escanear la etiqueta de un equipo trasladado y usar el calendario del teléfono.
- **Por confirmar:** en local, el QR de la demo lleva a `localhost`, así que un celular no lo abre. Con el dominio de la Fase 6, sí. Mientras tanto,
  debajo de la etiqueta hay un enlace al mismo equipo.

### Lo que encontró la CI antes de publicar la 0.5.0 (2026-12-29)

- **El cupo de renovación de la sesión sube solo en `docker-compose.e2e.yml`** (600). Ahí todas las personas salen de una misma conexión, y cada
  página que se abre renueva la sesión: en GitHub, que corre más rápido, pasaban de 60 por minuto. El real sigue en 60, y una prueba falla si
  el valor mayor aparece en otra configuración. Los demás cupos no cambian en ninguna parte.
- **La revisión de accesibilidad falla si lo que ve es "Espera un momento" o un error del sistema.** Antes podía darlos por buenos en lugar de la
  página que quería revisar.
- **El calendario cabe por su estilo, no por un ajuste posterior.** Al achicar la ventana de golpe se salía un instante.
- **Las pruebas leen el QR módulo por módulo, sin buscarlo como en una foto.** El código de cada equipo es al azar, y con uno de cada 200 el lector
  de las pruebas (ZXing) no encontraba el QR en una imagen perfectamente recta, aunque estaba bien dibujado. Con la lectura exacta se midieron 20.000
  códigos en la etiqueta y 20.000 en el PDF: ninguno falló. Dos de los que antes fallaban quedaron como casos fijos.
- **Pendiente para la Fase 6:** escanear con un celular la etiqueta de un código difícil, como `VT-SU57466E`. Las pruebas demuestran que el dibujo es
  correcto, no que todas las cámaras lo encuentren.

## 2026-12-29: detrás de un proxy, la IP real antes de publicar la demo (pendiente para la Fase 6)

Lo pidió el dueño. Los límites de renovación, de invitaciones, de inicio de sesión y los cupos de la demo se cuentan por la IP de quien llama. Detrás
del proxy del hosting, la API podría ver a todos con la misma: un solo visitante gastaría el cupo de los demás y los bloquearía a todos juntos.

Antes de publicar:

1. Configurar `ForwardedHeaders` solo con el proxy de confianza del hosting. Si se aceptara de cualquiera, bastaría inventar la cabecera para
   saltarse los límites.
2. Una prueba con dos IP detrás del mismo proxy: el cupo de una no afecta a la otra. Y otra con la cabecera falsa, que no se debe creer.
3. Comprobarlo ya publicado, con dos conexiones distintas, antes de compartir la dirección.

## 2026-12-29: con datos reales, las migraciones no se aplican solas (pendiente para la Fase 6)

Lo decidió el dueño. En una base con datos reales, ninguna migración se aplica al arrancar la API. Cada una lleva, en este orden:

1. Copia de seguridad, y comprobar que se puede restaurar.
2. Aprobación del dueño.
3. Aplicarla a mano, como un paso aparte del despliegue.

**Cómo está hoy.** `BaseDatos:AplicarMigraciones` viene en `false` y solo `appsettings.Development.json` la activa. Por eso la API de desarrollo,
que corre con el entorno Development, sí las aplica al arrancar. Nada impide activarla por error en producción.

**Qué falta en la Fase 6:** que la API no arranque si esa opción está activa fuera de Development, con su prueba; que tampoco arranque, y lo diga, si a
la base le faltan migraciones; y escribir el procedimiento. La demo queda aparte: sus datos son ficticios y se borran en cada reinicio.
