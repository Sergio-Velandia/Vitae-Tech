# Probar Vitae Tech desde un celular

El QR de la etiqueta de activo abre `{App__UrlFrontend}/equipos/{código}`. Para escanearlo con un celular de verdad
hacen falta dos cosas que `localhost` no da:

- **Una dirección que el celular alcance.** `localhost` en el celular es el propio celular. Hay que usar la IP del
  computador en la red Wi-Fi (por ejemplo, `192.168.1.50`).
- **https.** La sesión se renueva con una cookie `Secure`, y el navegador solo la guarda y la envía por https. Por
  http en una IP de red el login funcionaría, pero la sesión se perdería al recargar.

Por eso, en desarrollo se usa un certificado firmado por una autoridad local creada con
[mkcert](https://github.com/FiloSottile/mkcert). El celular confía en él cuando se le instala esa autoridad.

Solo es para desarrollo. Nunca uses este certificado ni esta autoridad en un servidor publicado.

## Qué se puede probar hoy

| Pieza | Estado |
|---|---|
| La API por https en la IP de la red (`https://IP:8443`), con Swagger | Disponible |
| Login, renovación con la cookie y cierre de sesión desde el navegador del celular | Disponible, desde Swagger y desde el frontend |
| El frontend por https en la IP de la red (`https://IP:5173`): inicio de sesión, invitación y tema | Disponible (`npm run dev:red`) |
| El QR de la etiqueta abre la ficha del equipo: datos, foto, línea de vida y PDF del historial | Disponible |

## 1. Requisitos

- Docker y Node.js en el computador.
- mkcert. En Windows: `winget install FiloSottile.mkcert` (abre una terminal nueva para que quede en el PATH). En macOS:
  `brew install mkcert`. En Linux, sigue las instrucciones de su repositorio.
- El celular y el computador en la misma red Wi-Fi. Las redes de invitados o de hoteles suelen aislar a los equipos
  entre sí; en ellas no funciona.

## 2. Crear el certificado

```bash
node scripts/certificado-local.mjs
```

El script detecta la IP del computador en la red (descarta las interfaces virtuales de WSL, Docker y máquinas
virtuales), crea con mkcert la autoridad local si no existe y genera `.certs/vitae-local.pem` y
`.certs/vitae-local-key.pem`, válidos para `localhost` y esa IP. La carpeta `.certs/` está en `.gitignore`.

Si detecta una IP equivocada, pásale la correcta: `node scripts/certificado-local.mjs 192.168.1.50`. Si mkcert no está
en el PATH, indica su ruta con la variable `MKCERT`.

Al terminar imprime dos cosas: las líneas para tu `.env` y la ruta de `rootCA.pem`, la autoridad que vas a instalar en
el celular.

## 3. Configurar y levantar la API

Agrega a tu `.env` las líneas que imprimió el script (también están en `.env.example`):

```bash
IP_RED_LOCAL=192.168.1.50
APP_URL_FRONTEND=https://192.168.1.50:5173
```

Y levanta con el archivo adicional:

```bash
docker compose -f docker-compose.yml -f docker-compose.red-local.yml up --build -d
```

- La API sigue en `http://localhost:8080` para el computador.
- Además escucha por https en `https://IP:8443`, publicado solo en la IP de la red.
- `App__UrlFrontend` apunta a `APP_URL_FRONTEND`: con eso los enlaces de invitación y el QR de las etiquetas abren
  en el celular, y CORS acepta ese origen.

Para volver a lo normal, levanta sin el archivo adicional: `docker compose up -d`.

Luego levanta el frontend con el mismo certificado (necesitas Node.js 24 LTS):

```bash
cd web
npm ci
npm run dev:red
```

Sirve `https://IP:5173` en todas las interfaces de red del computador y reenvía `/api` a la API en
`http://localhost:8080`. Así el celular habla con un solo origen y la cookie de la sesión viaja por https. Si falta
el certificado, Vite se detiene y dice cómo crearlo.

En Windows, si PowerShell responde que la ejecución de scripts está deshabilitada, usa `npm.cmd` en lugar de `npm`
(`npm.cmd run dev:red`): evita el script que la directiva bloquea, sin cambiar la configuración del equipo.

## 4. Dejar pasar las conexiones en el firewall

En Windows, la red Wi-Fi debe estar como **privada** (Configuración, Red e Internet, Wi-Fi, la red, Tipo de perfil de
red). Si Windows pregunta si permite a Docker aceptar conexiones, acepta solo para redes privadas.

Si la aplicación abre en el computador y no en el celular, casi siempre es el firewall: lo que Windows le permitió a Node pudo quedar solo para
redes públicas, y en una privada lo bloquea. Abre los dos puertos, solo para tu red, en una PowerShell como administrador:

```powershell
New-NetFirewallRule -DisplayName "Vitae Tech (desarrollo en red local)" -Direction Inbound -Protocol TCP -LocalPort 8443,5173 -Action Allow -Profile Private -RemoteAddress LocalSubnet
```

Para la aplicación basta el 5173; el 8443 es para abrir Swagger desde el celular.

Para quitarla después: `Remove-NetFirewallRule -DisplayName "Vitae Tech (desarrollo en red local)"`.

## 5. Instalar la autoridad en el celular

Copia al celular **solo** `rootCA.pem` (por cable, correo o la nube). En la misma carpeta está `rootCA-key.pem`: no la
copies ni la compartas, porque con ella se puede firmar un certificado para cualquier sitio y tu celular lo creería.

**Android** (los nombres cambian un poco según el fabricante):

1. Si el celular no acepta el archivo, cámbiale la extensión a `rootCA.crt`.
2. Ajustes, Seguridad y privacidad, Más ajustes de seguridad, Cifrado y credenciales, Instalar un certificado,
   Certificado de CA.
3. Acepta el aviso y elige el archivo.
4. Usa Chrome: confía en las autoridades que instala el usuario. Firefox para Android, no por defecto.

**iPhone o iPad:**

1. Abre el archivo (desde Archivos, AirDrop o el correo). iOS dice que descargó un perfil.
2. Ajustes, General, VPN y gestión de dispositivos: instala el perfil.
3. Ajustes, General, Información, Ajustes de confianza de certificados: activa la confianza total para la autoridad de
   mkcert. Sin este paso, Safari la sigue rechazando.

## 6. Probar

En el celular, abre `https://IP:8443/swagger` (con la IP de tu `.env`).

1. Debe cargar sin advertencia de seguridad. Si aparece, la autoridad no quedó instalada o el certificado no incluye
   esa IP.
2. Inicia sesión con `POST /api/auth/login` (los usuarios de prueba están en `src/VitaeTech.Api/Datos/SeedDesarrollo.cs`).
   La respuesta trae el `tokenAcceso`; el refresh queda en la cookie `vitae_sesion`, que la página no puede leer.
3. Ejecuta `POST /api/auth/refresh` sin cuerpo: responde 200 con un token nuevo. Eso prueba que el navegador del
   celular guardó la cookie y la envió por https.
4. Ejecuta `POST /api/auth/logout` (204) y luego `POST /api/auth/refresh` otra vez: responde 401, la sesión terminó.

Desde el computador se puede hacer la misma prueba con curl. En Windows hace falta `--ssl-no-revoke`, porque los
certificados de mkcert no publican lista de revocación (la cadena se sigue verificando con la autoridad):

```bash
curl --ssl-no-revoke --cacert "$(mkcert -CAROOT)/rootCA.pem" -I https://IP:8443/swagger/index.html
```

Con el frontend levantado, la misma prueba desde la aplicación:

1. Abre `https://IP:5173` en el celular: muestra "Iniciar sesión", sin advertencia de seguridad.
2. Inicia sesión con un usuario de prueba: llegas a "Equipos".
3. Recarga la página: sigues dentro. El token de acceso se perdió al recargar y la cookie recuperó la sesión.
4. Pulsa "Cerrar sesión" y recarga: vuelve a pedir el inicio de sesión.

### El QR de la etiqueta

Con `APP_URL_FRONTEND` en la IP de la red, el QR de cada etiqueta lleva a `https://IP:5173/equipos/{código}`.

1. En el computador, abre `https://IP:5173/equipos/VT-TREB0001` e inicia sesión con un usuario que vea ese equipo
   (en el seed, el admin o la clienta con dos empresas). La etiqueta de activo aparece en la ficha.
2. Cierra la sesión en el celular si la tenías abierta y escanea el QR de la pantalla con la cámara.
3. El celular abre la ficha y pide iniciar sesión con el texto "Inicia sesión para ver el equipo VT-TREB0001".
4. Al entrar vuelves a la ficha: etiqueta, datos, foto si tiene y la línea de vida. Solo el servicio en curso empieza
   abierto, con sus etapas.
5. Pulsa "Descargar historial en PDF": se descarga `historial-VT-TREB0001.pdf`, sin la parte interna (notas, precio
   ni minutos) ni "asignado a".
6. Con un usuario que no ve ese equipo (en el seed, el cliente de una sola empresa) la ficha dice "Equipo no
   encontrado", lo mismo que con un código que no existe.

Si el QR abre `localhost`, la API se levantó sin `docker-compose.red-local.yml` o sin `APP_URL_FRONTEND` en `.env`.

## Si la IP cambia

El router puede darle otra IP al computador. Entonces el certificado deja de servir para la nueva: vuelve a ejecutar
`node scripts/certificado-local.mjs`, actualiza `IP_RED_LOCAL` y `APP_URL_FRONTEND` en `.env` y levanta otra vez. Para
que no cambie, reserva la IP del computador en el router.

## Al terminar

- Quita la autoridad del celular: en Android, Cifrado y credenciales, Credenciales de usuario; en iPhone, borra el
  perfil en VPN y gestión de dispositivos.
- Quita la regla del firewall si la creaste.
- El certificado vence a los 27 meses. `.certs/` se puede borrar cuando quieras; se regenera con el script.
