# Si el técnico olvida su contraseña

Un cliente que olvida la suya le pide otro enlace al técnico. El técnico no tiene a quién pedírselo: hasta la Fase 6, cuando
llegue la recuperación por correo, se genera el enlace desde la base de datos. Solo puede hacerlo quien administra el
servidor.

La base guarda la huella de la contraseña, no la contraseña: no se puede leer, solo reemplazar.

1. Abre la base, en la carpeta del proyecto y con los contenedores encendidos:

   ```bash
   docker compose exec postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"'
   ```

2. Pega esta consulta con el correo del técnico en lugar de `correo@ejemplo.test`:

   ```sql
   WITH secreto AS MATERIALIZED (
       SELECT replace(gen_random_uuid()::text || gen_random_uuid()::text, '-', '') AS token
   ), enlace AS (
       INSERT INTO invitacion (id, usuario_id, hash_token, creada_por, creada_en, expira_en)
       SELECT gen_random_uuid(), u.id, encode(sha256(convert_to(s.token, 'UTF8')), 'hex'), u.id, now(), now() + interval '1 hour'
       FROM usuario u, secreto s
       WHERE u.correo = 'correo@ejemplo.test' AND u.rol = 'admin' AND u.activo
       RETURNING id
   )
   SELECT '/invitacion#token=' || s.token AS enlace FROM secreto s WHERE EXISTS (SELECT FROM enlace);
   ```

   Si responde `(0 rows)`, el correo no es de un técnico activo.

3. Abre en el navegador la dirección de la app seguida de lo que respondió, por ejemplo
   `http://localhost:5173/invitacion#token=…`, y crea la contraseña nueva. Escribe `\q` para salir de la base.

El enlace sirve una vez y vence en una hora. Es como una contraseña: no lo pegues en un chat ni lo guardes. Al usarlo se
cierran todas las sesiones abiertas del técnico.
