# CLAUDE.md: Vitae Tech

Hoja de vida digital de los equipos de cómputo que atiende un técnico independiente. Proyecto de grado.
Backend en .NET 10; el frontend (React + TypeScript, ver diagrama C4) llega en fases posteriores.

## Reglas de trabajo

- Se sigue el PLAYBOOK del dueño: `C:\Users\Invitado 1\Documents\Skills-MdS\PLAYBOOK.md` (fases, plan antes de código,
  commits en español, SemVer, push y tags solo con OK, no añadir dependencias sin preguntar).
- Contexto de los demás proyectos: `ECOSISTEMA.md` en la misma carpeta.
- Si una regla del PLAYBOOK choca con este archivo, gana este archivo, pero hay que avisarlo.
- Decisiones importantes, con fecha y porqué: [docs/decisiones.md](docs/decisiones.md).
- Datos de ejemplo siempre ficticios. Nada de datos personales reales en el repo ni en el historial.

## Fases (6 en total)

| Fase | Qué | Estado |
|---|---|---|
| 1 | Autenticación, roles y aislamiento entre empresas (solo backend) | hecha, `v0.1.0` |
| 2 | Por definir con el dueño (candidatos: ficha técnica, alta y QR) | pendiente |
| 3–6 | Historial y eventos, informes PDF, privacidad (Ley 1581), frontend | pendientes |

## Stack

.NET 10 (LTS) · ASP.NET Core Web API con controladores · EF Core 10 + Npgsql · PostgreSQL 17 ·
JWT con refresh token rotativo · Swashbuckle · xUnit v3 + WebApplicationFactory + Testcontainers ·
Docker Compose · GitHub Actions.

Versiones de paquetes centralizadas en `Directory.Packages.props`. La versión del proyecto vive en
`Directory.Build.props` (`<Version>`) y se sincroniza con `CHANGELOG.md`, el tag y la tabla de Estado del README.

## Mapa del código

Un solo proyecto de API, una carpeta por componente del diagrama C4:

| Carpeta | Componente C4 | Qué hay |
|---|---|---|
| `src/VitaeTech.Api/Dominio` | — | Entidades del ER: Empresa, Usuario, Membresia, Equipo y enums |
| `src/VitaeTech.Api/Datos` | Acceso a datos | DbContext, configuraciones EF, migraciones, seed de desarrollo |
| `src/VitaeTech.Api/Acceso` | Política de acceso por empresa | `IContextoUsuario` y alcances (Ninguno, Empresas, Total) |
| `src/VitaeTech.Api/Autenticacion` | Autenticación | Login, refresh rotativo, /me, emisión y validación de JWT |
| `src/VitaeTech.Api/Empresas`, `Usuarios` | Empresas y usuarios | CRUD admin de empresas, usuarios y membresías |
| `src/VitaeTech.Api/Inventario` | Inventario | CRUD admin de equipos y consulta para clientes |
| `src/VitaeTech.Api/Documentacion` | — | Configuración de Swagger |
| `tests/VitaeTech.Api.Tests` | — | Pruebas de integración con PostgreSQL real |

## Reglas técnicas que no se rompen

- **El aislamiento por empresa vive solo en los filtros globales de `VitaeDbContext`.** Ningún controlador filtra
  por empresa a mano. El admin ve todo porque `ContextoUsuarioHttp` le da alcance `Total` de forma explícita; sin
  usuario o con rol desconocido el alcance es `Ninguno` (no se ve nada).
- Un recurso de otra empresa responde **404**, nunca 403: no se revela que existe.
- Login: mismo 401 y mismo mensaje para correo inexistente, clave incorrecta y usuario inactivo.
- Base de datos en snake_case; enums guardados como texto (`"persona_natural"`, `"de_baja"`) con CHECK.
- Secretos solo por variables de entorno o user-secrets (`Jwt__Clave`, `ConnectionStrings__Postgres`).
  Las credenciales de prueba viven solo en `Datos/SeedDesarrollo.cs`, nunca en el README.
- Toda regla de acceso nueva lleva su prueba que falle si se rompe (ver `AislamientoTests`).
- Advertencias = errores; `dotnet format --verify-no-changes` debe pasar.

## Comandos

```bash
dotnet build VitaeTech.slnx
dotnet test --solution VitaeTech.slnx          # requiere Docker corriendo (Testcontainers)
dotnet format VitaeTech.slnx --verify-no-changes
dotnet ef migrations add <Nombre> -p src/VitaeTech.Api -o Datos/Migraciones
docker compose up --build                       # requiere .env (copiar .env.example)
```

## Diseño

Todo lo que se vea de Vitae Tech (frontend de las fases siguientes, README, Swagger) sigue las guías del dueño en
`C:\Users\Invitado 1\Documents\Skills-MdS\`:

- `guia-maestra-diseno-web.md`: identidad visual, reglas de interfaz, UX copy, sistema de diseño, accesibilidad,
  crítica y checklist de entrega.
- `guia-animacion-web.md`: movimiento.
- `ECOSISTEMA.md`: identidad compartida con los demás proyectos.

Obligatorio en el frontend:

- **Paleta:** tema oscuro por defecto con tema claro opcional. Acento propio de Vitae Tech, que no se parezca a los
  de Moss (verde musgo), Nexus (coral) ni el portafolio (dorado y grafito). Colores como tokens, nunca hex sueltos.
- **Tipografía:** una o dos familias elegidas a propósito (no Inter por defecto), **autoalojadas** (nada de Google
  Fonts), base de 16 px, líneas de menos de ~80 caracteres.
- **Animaciones:** solo `transform` y `opacity`, nunca `transition: all`, un único momento protagonista por pantalla,
  `prefers-reduced-motion` respetado animación por animación.
- **Accesibilidad:** WCAG 2.1 AA verificada (contraste ≥ 4,5:1 en texto, ≥ 3:1 en componentes), foco visible,
  todo usable con teclado, áreas táctiles ≥ 44 px, alternativa textual para gráficos y diagramas.
- **Evitar las señales de plantilla** de la sección 4.3 de la guía (eyebrows en mayúsculas, listas "A · B · C",
  flechas "→" decorativas, hover que eleva cada tarjeta, emojis como iconos, degradados morados).
- Verificar con capturas reales a 375, 768, 1024 y 1440 px antes de dar algo por terminado.
- Interfaz en español; textos según la sección 7 de la guía (CTAs con verbo, errores con qué pasó y cómo arreglarlo).
