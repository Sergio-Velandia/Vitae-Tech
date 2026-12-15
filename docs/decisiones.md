# Decisiones

Una entrada por decisión importante: fecha, qué se decidió y por qué. Evita volver a discutir lo mismo.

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

Cada renovación invalida el refresh token usado y entrega uno nuevo. Si alguien presenta uno ya rotado, se asume robo
y se revocan **todas** las sesiones del usuario (también la legítima). Es más estricto que revocar solo la cadena de
ese dispositivo, pero más simple y seguro.

## 2026-12-15: cada petición comprueba que el usuario siga vigente

Además de validar la firma del JWT, se consulta en la base que el usuario siga activo, sin datos borrados y con el
mismo rol. Cuesta una consulta por petición (por clave primaria) y a cambio desactivar a alguien corta su acceso sin
esperar a que venza el token (15 minutos).

## 2026-12-15: DELETE de empresa y de usuario desactiva, no borra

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
