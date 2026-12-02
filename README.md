# Cardi Raite — PWA de viajes compartidos para la UTTT

Aplicación web progresiva (PWA) en **.NET 8 Web API + EF Core + SQL Server local**.
Los alumnos de la Universidad Tecnológica de Tula-Tepeji que tienen vehículo
y pase de estacionamiento ofrecen sus lugares libres a compañeros que viajan
en la misma dirección. Uno de los extremos de cada viaje es siempre el campus UTTT.

**Equipo:** Kevin Avendaño Ramírez, Horacio Emir Gervacio Pacheco,
Brandon Uriel Calixto García, Jonathan Mendoza Martínez.

**Excluido en esta versión (según el PDF del proyecto):** procesamiento de
pagos (la aportación se cobra en efectivo o por transferencia entre las
partes) y rastreo GPS en tiempo real. Tampoco se usa Azure todavía:
primero funciona perfecto en local, Azure vendrá después.

## Qué incluye

- **Usuarios:** Pasajero / Conductor / Administrador. Un alumno es pasajero
  y se vuelve conductor al registrar vehículo y ser aprobado por el admin.
- **Conductores y vehículos:** licencia, pase de estacionamiento, marca,
  modelo, año, color, placas, tarjeta de circulación y asientos.
- **Viajes:** origen, destino, fecha/hora, aportación, lugares, tipo
  único/recurrente y estado. Un extremo siempre es el campus UTTT.
- **Reservas con control de cupo:** transacción + `RowVersion` (concurrencia
  optimista). Nunca se excede la capacidad; cancelar devuelve el lugar.
- **Calificaciones mutuas 1-5, reportes, notificaciones y panel admin**
  (validar conductores, atender reportes, suspender cuentas, estadísticas).
- **Auth JWT** con `PasswordHasher` (nunca se guarda la contraseña en texto).
  El correo institucional se valida contra `AllowedEmailDomains`
  (por defecto `uttt.edu.mx` — hay que confirmar el dominio exacto con la universidad).
- **PWA en `wwwroot/`:** login/registro, buscar viajes, publicar viaje,
  mis reservas, perfil y panel admin básico. Instalable, con service worker.

## Novedades v2 (estilo BlaBlaCar)

Versión 2, noviembre 2026. La idea es la misma que BlaBlaCar, pero solo
para estudiantes de la UTTT. Migración `V2BlaBlaCar` (tablas nuevas:
`Mensajes` y `RutasFavoritas`).

### Backend nuevo
- **Solicitudes de reserva:** reservar ya no confirma directo. La reserva
  nace como `Solicitada` (el lugar queda apartado), el conductor la
  **acepta** (`POST /api/reservas/{id}/aceptar`) o la **rechaza**
  (`POST /api/reservas/{id}/rechazar`, y el lugar vuelve). Cancelar admite
  `Solicitada` y `Activa` y también devuelve el lugar.
- **Mensajes dentro de la app:** `GET /api/mensajes/viaje/{id}` y
  `POST /api/mensajes`. Solo el conductor y los pasajeros con solicitud o
  reserva en ese viaje pueden leer y escribir. Sin teléfonos en el chat.
- **Rutas favoritas:** `GET/POST/DELETE /api/rutas-favoritas` para guardar
  tus rutas de siempre y buscarlas con un toque.
- **Detalle de viaje** (`GET /api/viajes/{id}/detalle`): conductor con
  promedio, reseñas y verificaciones, vehículo, reseñas recientes y tu
  reserva. El teléfono del conductor **solo** se muestra si tienes una
  reserva Activa en ese viaje.
- **Perfil público** (`GET /api/usuarios/{id}/perfil`): nombre, promedio,
  viajes, verificaciones y reseñas. Nunca muestra correo, matrícula ni
  teléfono.
- **Búsqueda avanzada** (`GET /api/viajes/buscar`): origen, hora desde/hasta,
  aportación máxima, mínimo de lugares, solo conductores verificados y
  ordenar por hora, precio o valoración. Con `pagina` y `tamanoPagina`
  devuelve `{ total, pagina, tamanoPagina, viajes }`; sin ellos, la lista
  directa de siempre.
- **Viaje de regreso** (`POST /api/viajes/{id}/regreso`): crea el viaje
  inverso con los mismos lugares, aportación y vehículo.
- **Calificar pasajeros:** el conductor ya puede calificar a sus pasajeros
  desde "Solicitudes y pasajeros" cuando el viaje ya pasó.

### Frontend nuevo
- **Buscar:** hero con buscador grande, datalist de localidades UTTT
  (Campus UTTT, Tepeji, Tula, Atitalaquia, Atotonilco, Tlaxcoapan),
  chips de rutas populares y tus rutas favoritas con estrellita.
- **Resultados estilo BlaBlaCar:** hora grande, línea de ruta con dos
  puntos, precio grande, conductor verificado con estrellas y lugares
  con puntitos. Filtros: ordenar, aportación máx, solo verificados, hora.
- **Detalle:** perfil del conductor, vehículo, selector de asientos de
  auto con precio total, reseñas y botón "Solicitar lugar".
- **Publicar:** asistente en 5 pasos con barra de progreso y opción de
  publicar también el regreso.
- **Mis viajes:** pestañas Próximos / Pasados / Como conductor /
  Como pasajero, con solicitudes por aceptar o rechazar.
- **Mensajes, Perfil y Admin** con el nuevo diseño (misma paleta:
  azul `#0B3D66`, teal `#0E7C6B`, ámbar `#F2A93B` solo para CTA).

### Cómo probar el flujo completo
1. Entra como **Carlos** (`carlos.perez@uttt.edu.mx` / `Carlos123*`),
   busca un viaje de Ana (Campus UTTT → Tula de Allende) y pulsa
   "Solicitar lugar". Verás "Solicitud enviada, esperando confirmación".
2. Cierra sesión y entra como **Ana** (`ana.lopez@uttt.edu.mx` /
   `Ana123*`). En "Mis viajes" → "Como conductor" → "Ver solicitudes
   y pasajeros" acepta la solicitud de Carlos.
3. Vuelve a entrar como Carlos: su reserva ya dice "Confirmada" y en
   el detalle del viaje ya se ve el teléfono de Ana.
4. En "Mensajes" escribe a Ana desde el chat del viaje.
5. Publica un viaje como Ana marcando "Publicar también el viaje de
   regreso" y comprueba que se creó el inverso.
6. Califica: Carlos califica a Ana al terminar el viaje, y Ana califica
   a Carlos desde "Solicitudes y pasajeros".

## Cómo correrlo en Visual Studio Community (Windows)

1. **Abrir la solución:** doble clic en `CardiRaite.sln` (o Archivo → Abrir → Proyecto/Solución).
2. **Revisar la cadena de conexión** en
   `src/CardiRaite.Api/appsettings.Development.json`. Cambia `Server=` por
   tu instancia de SQL Server, por ejemplo:
   - `(localdb)\MSSQLLocalDB` (LocalDB, lo más común en Visual Studio), o
   - `localhost\SQLEXPRESS`
   - Deja `Database=CardiRaiteDb;Trusted_Connection=True;TrustServerCertificate=True`.
   - Este archivo NO se sube a GitHub (está en `.gitignore`).
3. **La base se crea sola al arrancar (Fase 0).** En desarrollo ya NO
   hace falta correr `Update-Database`: al arrancar, la app aplica
   las migraciones pendientes con `Migrate()` y después siembra la
   demo si la base está vacía. Las migraciones siguen siendo la
   fuente de verdad (si cambias el modelo, crea una migración con
   `Add-Migration Nombre`); lo único que cambió es que ya no hay
   que aplicarlas a mano. Si tu base local se creó con el viejo
   `EnsureCreated()` (v1), `Migrate()` va a fallar porque las tablas
   ya existen sin historial: borra la base (`DROP DATABASE
   CardiRaiteDb;`) y deja que `Migrate()` la cree de nuevo, o corre
   el script `database/CardiRaite.sql` en una base vacía.
   En producción NO se migra automáticamente: ahí se usa
   `Update-Database` o el script SQL revisado. Para Azure SQL, primero
   crea `CardiRaiteDb` desde Azure Portal (o ejecuta
   `database/01_RecrearBaseAzure.sql` desde SSMS/VS Code conectado a
   `master` si no hay datos importantes), abre Query Editor sobre
   `CardiRaiteDb` y después ejecuta `database/CardiRaite.sql`.
4. **Ejecutar:** pulsa **F5** (o el botón ▶). Se abre el navegador.
5. **Probar la API en Swagger:** ve a `/swagger`, usa
   `POST /api/auth/login`, copia el token, pulsa **Authorize** y escribe
   `Bearer <token>`.
6. **Probar la PWA:** ve a `/` (la raíz). Desde el celular, abre la misma
   dirección en la red local. Para instalarla: menú del navegador →
   “Instalar app” / “Agregar a pantalla de inicio”.

## Base de datos con script SQL (sin migraciones)

Si prefieres crear la base directo en SQL Server Management Studio,
usa el script `database/CardiRaite.sql` (generado con
`dotnet ef migrations script`, migraciones `Inicial` y `V2BlaBlaCar`):

1. Abre SSMS, conéctate a `(localdb)\MSSQLLocalDB` o `localhost\SQLEXPRESS`.
2. Abre `database/CardiRaite.sql` y pulsa Ejecutar (F5).
3. Crea la base `CardiRaiteDb`, las 9 tablas y los datos demo.
   Al final verás los conteos: 3 usuarios, 1 vehículo, 2 viajes, 1 reserva.
4. Después, en Visual Studio, **no** ejecutes `Update-Database` sobre
   esa misma base sin antes revisar: la migración ya está registrada
   en `__EFMigrationsHistory`, así que EF no la volverá a aplicar.
   Y la app no volverá a sembrar datos porque `Usuarios` ya no está vacía.

El script se ejecuta una sola vez en una base vacía. Para empezar
de cero: `DROP DATABASE CardiRaiteDb;` y vuelve a ejecutarlo.


## Fase 0 — Cimientos (v3)

Lo que cambió en esta fase (noviembre 2026, sin tocar el flujo de negocio):

1. **CORS cerrado.** Antes la API aceptaba peticiones de cualquier página
   web (`AllowAnyOrigin`). Ahora solo acepta los orígenes de
   `Cors:AllowedOrigins` en `appsettings.json` (`https://localhost:7019`
   y `http://localhost:5160`), más cualquier puerto de `localhost` en
   desarrollo. Para probar desde el celular en tu red Wi-Fi, añade la
   IP de tu PC a `Cors` en `appsettings.Development.json` (ver ejemplo
   comentado en ese archivo; la IP la ves con `ipconfig`).
2. **Migraciones al arrancar.** Se quitó `EnsureCreated()` (creaba las
   tablas sin registrar las migraciones y rompía `Update-Database`).
   En desarrollo, al arrancar se aplica `Migrate()` y luego el Seed.
   En producción no se migra solo: `Update-Database` o el script SQL.
3. **Errores uniformes.** El middleware `Middlewares/ManejadorErroresMiddleware.cs`
   (lo primero del pipeline) devuelve siempre
   `{ codigo, mensaje, correlationId }` en español ante errores no
   controlados, sin stack traces. Cada solicitud tiene su
   `X-Correlation-Id` en el header, que también queda en los logs.
   Los errores que los controladores ya devuelven (400/404/409) siguen
   igual; la uniformización completa es Fase 3 (Result&lt;T&gt;).
   El login devuelve el formato uniforme en sus errores
   (`CREDENCIALES_INVALIDAS`, `CUENTA_SUSPENDIDA`).
4. **Logs con Serilog.** Consola + archivo `logs/cardi-raite-YYYY-MM-DD.log`
   (un archivo por día, se guardan 14 días). `logs/` está en `.gitignore`.
   Nunca se loguean contraseñas, tokens ni cadenas de conexión.
5. **Validación con FluentValidation.** Validadores en `Validators/`
   (registro, login, viaje, reserva, vehículo, calificación, reporte,
   mensaje), con mensajes en español. Conviven con las DataAnnotations
   de los DTOs (que se mantienen, ahora también con mensajes en español).
   Nota: el paquete es `FluentValidation.AspNetCore` **11.3.1** (la
   última versión existente de ese paquete; la 11.9.2 no existe para
   el paquete AspNetCore, solo para `FluentValidation` base).
6. **Secretos en User Secrets.** El proyecto ya tiene su `UserSecretsId`
   en el `.csproj`. Ver la sección siguiente.

### Cómo probar la Fase 0
- **CORS:** desde otra página web, llamar a la API debe fallar por CORS;
  desde la PWA y desde Swagger debe funcionar normal.
- **Errores:** `POST /api/auth/login` con un correo que no existe devuelve
  `401` con `{ codigo: "CREDENCIALES_INVALIDAS", mensaje: "Correo o contraseña incorrectos.", correlationId: "..." }`
  y el header `X-Correlation-Id`.
- **Validación:** `POST /api/auth/registro` con contraseña de 5 caracteres
  devuelve `400` con el mensaje en español ("al menos 8 caracteres").
- **Logs:** al arrancar, se crea `logs/cardi-raite-<fecha>.log` con el
  inicio de la app; cada error queda registrado con su correlationId.
- **Migraciones:** borra la base local y arranca la app: las tablas se
  crean solas con `Migrate()` y la demo se siembra.

## Mejoras de experiencia (v3)

Noviembre 2026. Tiempo real, edición de viajes, pasajeros como
credenciales y rediseño con la paleta de la UTTT. No toca la lógica
de cupo de reservas ni la Fase 1 (verificación de correo, documentos
y contacto de emergencia, que sigue pendiente).

### 1. Tiempo real con SignalR
- Hub en `Hubs/CardiRaiteHub.cs`, en `/hubs/cardi-raite`. El cliente
  SignalR se carga del CDN en `index.html` (`@microsoft/signalr@8.0.7`)
  con `withAutomaticReconnect`. Grupos: `usuario-{id}` (avisos
  personales, al conectar) y `viaje-{id}` (chat y cambios del viaje;
  solo entra el conductor o quien tiene reserva Solicitada/Activa).
- Eventos del servidor: `MensajeNuevo` (chat), `ReservaNueva` y
  `ReservaActualizada` (conductor y pasajero), `ViajeActualizado`
  (editar/cancelar viaje) y `NotificacionNueva` (aviso personal).
  Los controladores de mensajes, reservas y viajes ya emiten estos
  eventos al guardar (la notificación sigue guardándose en la tabla
  `Notificaciones` como siempre).
- En el chat se ve el estado: punto verde **"En línea"**, ámbar
  **"Conectando…"** o gris **"Sin conexión — actualizando cada 15 s"**.
  Si SignalR no conecta (CDN bloqueado o sin red), el chat hace
  polling cada 15 s y el envío de mensajes sigue por REST como antes.
  Si llega un mensaje con el chat cerrado, aparece un toast ("Nuevo
  mensaje de {nombre} en tu viaje") y sube el badge de **Mensajes** en
  la navegación inferior; al abrir el chat se marca como leído.
- **Nota técnica:** SignalR necesita `AllowCredentials()` en el CORS
  de Fase 0 (ya añadido, con orígenes específicos, jamás
  `AllowAnyOrigin`) y la sesión viaja en una cookie HttpOnly también
  para `/hubs` (ver `OnMessageReceived`
  en `Program.cs`). El service worker (`sw.js`, caché `cardi-raite-v3`)
  nunca cachea `/hubs`.

### 2. El conductor puede editar sus viajes
- `PUT /api/viajes/{id}` con `EditarViajeDto` (origen, destino, fecha,
  aportación, lugares) y validador FluentValidation en español.
  Solo el conductor dueño y solo si el viaje sigue activo; fecha
  futura; aportación $0–$200; el cupo no puede bajar de los lugares
  ya ocupados (Solicitada + Activa) → `409`. Si hay pasajeros
  confirmados y cambió fecha, ruta o aportación, se les notifica
  ("Tu viaje a {destino} cambió: nueva salida {fecha}") y se emite
  `ViajeActualizado`. La respuesta incluye `pasajerosAvisados`.
- En la PWA: botón **"Editar viaje"** en Mis viajes y en el detalle
  (solo el dueño), con un formulario prellenado; al guardar avisa
  cuántos pasajeros fueron notificados. Cancelar un viaje sigue
  pidiendo confirmación antes.

### 3. El conductor ve a sus pasajeros como credenciales
- Nuevo campo opcional **Carrera** en `Usuario` (migración
  `V3Credencial`; Ana y Carlos tienen "Ing. en Tecnologías de la
  Información"). Se puede poner al registrarse y editarse en el
  perfil (`PUT /api/usuarios/perfil`, que ahora también acepta
  nombre). La base se actualiza sola al arrancar en Development
  (Migrate de Fase 0); para crearla desde cero está el script
  `database/CardiRaite.sql` regenerado (incluye la columna Carrera).
- `GET /api/viajes/{id}/pasajeros`: solo el conductor dueño (o admin).
  Devuelve por reserva: nombre, matrícula, carrera, correo, teléfono,
  lugares, estado y fecha. El teléfono y el correo **solo** los ve el
  conductor dueño, nunca en endpoints públicos. Cualquier otro
  usuario recibe `403`.
- En el detalle del viaje, si soy el conductor, sección **"Mis
  pasajeros"** con una mini-credencial por pasajero: avatar de
  iniciales, nombre, matrícula grande, carrera, correo, teléfono
  (con enlace `tel:` para llamar) y badge de estado (Solicitada ámbar,
  Confirmada verde, Rechazada gris). Sin pasajeros: "Aún no tienes
  pasajeros en este viaje. Compártelo para llenar tus lugares."

### 4. Perfil como credencial escolar UTTT + rediseño visual
- Paleta tomada de **uttt.edu.mx**: azul vivo `#2275D7`, azul
  `#4A90E2`, dorado `#FED136`, azul acero `#3A7999`, oscuro `#222`.
  En variables CSS (`--azul-uttt`, `--azul-acero`, `--dorado-uttt`,
  `--azul-profundo: #0B3D66` para continuidad). El dorado es acento
  (botones secundarios, detalles, credencial), nunca fondo de textos
  largos. Header y hero con gradiente azul UTTT → azul profundo y
  franja dorada.
- **Mi perfil es una credencial escolar**: header azul UTTT con
  "Universidad Tecnológica de Tula-Tepeji" y "Cardi Raite · Credencial
  de alumno", avatar grande de iniciales, nombre, **matrícula en
  grande**, carrera, correo, teléfono, rol (Pasajero / Conductor
  verificado / Admin), vigencia "Ciclo escolar 2025-2026" y una
  franja tipo código de barras hecha con CSS. El perfil público del
  conductor usa la misma credencial en versión compacta.
- **Compartir viaje:** botón en el detalle que usa `navigator.share`
  si existe, si no copia el enlace con `#viaje-{id}`; al abrir la app
  con ese enlace y con sesión, se abre el detalle directamente.
- Tarjetas con ruta visual origen → destino, badges de estado,
  estados vacíos amables, toasts para eventos en tiempo real y
  navegación inferior en móvil (Buscar, Publicar, Mis viajes,
  Mensajes con badge de no leídos, Perfil). Botones grandes, textos
  en español claro y el flujo buscar → detalle → solicitar sigue
  siendo de 2 toques.

### Cómo probar estas mejoras
- **Tiempo real:** abre la PWA en dos ventanas (Ana conductora y
  Carlos pasajero), entra al chat del mismo viaje en ambas y escribe:
  el mensaje debe aparecer al instante en la otra, sin recargar.
  Cierra una ventana del chat y escribe desde la otra: debe llegar
  un toast y subir el badge de Mensajes.
- **Editar viaje:** como Ana, en Mis viajes → Editar, cambia la hora
  o la aportación y guarda. Carlos (con reserva confirmada) debe
  recibir la notificación "Tu viaje cambió".
- **Pasajeros:** como Ana, abre el detalle de su viaje: debe verse
  "Mis pasajeros" con la credencial de Carlos (matrícula, carrera,
  teléfono). Como Carlos, `GET /api/viajes/2/pasajeros` debe dar 403.
- **Credencial:** en Perfil se ve la credencial con tu matrícula y
  carrera; edita la carrera en el formulario de abajo y se actualiza.
- **Compartir:** en el detalle, "Compartir viaje" copia el enlace;
  ábrelo en otra pestaña con sesión y debe abrir ese viaje.
- **Sin SignalR:** bloquea el CDN o desconecta un momento: el chat
  debe mostrar "Sin conexión — actualizando cada 15 s" y seguir
  funcionando con recarga cada 15 s.

## Foto de perfil

Los alumnos pueden subir su foto de perfil desde **Perfil → Foto de
perfil** (también desde el celular, con la cámara o la galería).

**Cómo funciona:**
- Elige la imagen (JPG, PNG o WebP, máximo **2 MB**). Ves la vista
  previa de inmediato, antes de subirla.
- Al pulsar **Guardar foto**, el navegador reduce la imagen a un
  máximo de **512x512 px** y la convierte a JPEG (calidad 0.85), para
  que la subida sea rápida y no se guarden fotos gigantes.
- **Quitar foto** la borra y vuelves a verte con tus iniciales.
- La foto real se muestra en tu credencial de Perfil, en la
  credencial compacta del conductor, en las mini-credenciales de tus
  pasajeros y en los avatares del chat. Si no tienes foto, se siguen
  viendo tus iniciales (y si una foto falla al cargar, también se
  muestran las iniciales en su lugar).

**Límites y seguridad (backend):**
- Solo imágenes JPG, PNG o WebP: se verifica la extensión **y** los
  magic bytes del archivo, no solo lo que dice el navegador. Un
  `.exe` o `.txt` renombrado se rechaza con 400.
- Tamaño máximo 2 MB (400 si es mayor).
- El archivo se guarda en `wwwroot/uploads/perfiles/` con un nombre
  generado por el servidor: `{usuarioId}_{guid8}.{ext}`. Nunca se usa
  el nombre original del archivo, así no hay path traversal. Cada
  subida nueva usa un guid distinto (para que el navegador no muestre
  la foto vieja cacheada) y borra la foto anterior del usuario.
- Solo puedes subir o quitar **tu** foto: el usuario se toma del
  token JWT, el endpoint no recibe ningún id.
- Endpoints: `POST /api/usuarios/yo/foto` (multipart, campo `foto`,
  devuelve `{ fotoUrl }`) y `DELETE /api/usuarios/yo/foto`
  (devuelve `{ mensaje }`). La foto también se devuelve en
  `GET /api/usuarios/yo`, `/api/usuarios/{id}`, `/api/usuarios/{id}/perfil`,
  en la búsqueda y el detalle de viajes, en la lista de pasajeros y
  en los mensajes del chat.

**Dónde se guardan y Git:** las fotos viven en
`wwwroot/uploads/perfiles/` y **NO se versionan ni van en el zip**:
la carpeta está en `.gitignore` (solo se versiona el `.gitkeep`).
Al desplegar, esa carpeta se crea sola al subir la primera foto.
El service worker no cachea `/uploads/` (solo cachea los archivos
de la app), así la foto nueva se ve siempre actualizada.

## Verificación de correo (Fase 1)

Noviembre 2026. Ya no hace falta pedirle permiso a la universidad
para validar que quien se registra es un alumno real: el registro se
verifica con un **código de 6 dígitos que llega al correo
institucional** del alumno. Es el plan B sin la universidad (la opción
de inicio de sesión único con el SIGE sigue documentada aparte en
`Solicitud_SSO_UTTT_Cardi_Raite.md`, por si algún día la UTTT lo
aprueba).

**El flujo completo:**
1. El alumno se registra como siempre (nombre, matrícula, correo
   `@uttt.edu.mx`, contraseña, teléfono, carrera).
2. El registro **ya NO devuelve token**: responde 201 con
   `{ mensaje, correoInstitucional, requiereVerificacion: true }` y la
   app abre la pantalla de verificación.
3. Le llega un correo con un código de 6 dígitos (ej. `042781`).
   El código **vence a los 15 minutos** y solo sirve el último que se
   generó: al pedir uno nuevo, los anteriores se invalidan.
4. El alumno escribe el código en la app. Si es correcto, su correo
   queda verificado y la app le da el token (entra directo, sin
   volver a escribir su contraseña).
5. Si intenta entrar (login) antes de verificar, la API responde
   **403 `CORREO_NO_VERIFICADO`** y la app le abre la misma pantalla
   de verificación para ese correo.

**Endpoints nuevos (AuthController):**
- `POST /api/auth/registro` — igual que antes, pero sin token en la
  respuesta. Genera el primer código y lo envía.
- `POST /api/auth/verificar-correo` `{ correoInstitucional, codigo }`
  — verifica el código y devuelve el `AuthRespuestaDto` con el JWT.
  Sin código vigente: 400 `CODIGO_INVALIDO_O_EXPIRADO`. Código
  incorrecto: 400 `CODIGO_INCORRECTO` (dice cuántos intentos quedan).
- `POST /api/auth/reenviar-codigo` `{ correoInstitucional }` — pide un
  código nuevo. Si el correo ya está verificado: 400
  `CORREO_YA_VERIFICADO`.
- `POST /api/auth/login` — igual que antes, pero DESPUÉS de comprobar
  la contraseña y ANTES de dar el token: si el correo no está
  verificado, responde 403 `CORREO_NO_VERIFICADO`. Orden de las
  comprobaciones: existe → suspendido → contraseña → verificado.

**Límites (anti-abuso):**
- Código de 6 dígitos, aleatorio con `RandomNumberGenerator`
  (criptográfico), con ceros a la izquierda permitidos.
- El código **nunca se guarda en texto**: solo su hash SHA256
  (tabla `VerificacionesCorreo`: `CodigoHash`, `FechaExpiracion`,
  `Intentos`, `Usado`, `FechaUso`).
- **5 intentos fallidos** con el mismo código lo invalidan: hay que
  pedir uno nuevo. Así no se puede adivinar a fuerza bruta.
- **Cooldown de 60 s** entre un código y otro (429 `REENVIO_MUY_PRONTO`
  con `segundosRestantes`). **Máximo 5 códigos en la última hora**
  por correo (429 `DEMASIADOS_CODIGOS`).
- La comparación del código es en tiempo constante
  (`CryptographicOperations.FixedTimeEquals`).

**Configurar el envío de correos (SMTP):** la sección `"Smtp"` de
`appsettings.json` trae los valores de ejemplo. Con `Host` vacío la
app entra en **modo desarrollo**: no se envía ningún correo y el
código se escribe en el log (`logs/cardi-raite-YYYY-MM-DD.log` y
consola) con el mensaje `MODO DESARROLLO — código de verificación
para {correo}: {código}`. El código SOLO se loguea en ese modo;
con SMTP real configurado, el código no aparece en ningún log.
Si estamos fuera de Development y no hay SMTP, el registro y el
reenvío responden **503 `CORREO_NO_CONFIGURADO`**.

Para enviar correos de verdad con Gmail:
1. En tu cuenta de Google, activa la **verificación en 2 pasos**.
2. Crea una **contraseña de aplicación** (Google → Seguridad →
   Contraseñas de aplicaciones → elige "Correo" y tu dispositivo).
   Esa contraseña de 16 caracteres es la que usa la app, NO tu
   contraseña normal de Gmail.
3. En la terminal, desde `src/CardiRaite.Api/`:
   ```bash
   dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
   dotnet user-secrets set "Smtp:Puerto" "587"
   dotnet user-secrets set "Smtp:Usuario" "tu-correo@gmail.com"
   dotnet user-secrets set "Smtp:Clave" "la-contraseña-de-aplicación-de-16-caracteres"
   dotnet user-secrets set "Smtp:Remitente" "Cardi Raite <tu-correo@gmail.com>"
   ```
   La clave real va en **User Secrets, NUNCA en `appsettings.json`**
   ni en Git. `UsarSsl` ya viene en `true` y el puerto 587 es el de
   Gmail con TLS.
4. Registra una cuenta de prueba y revisa que el correo llegue.

**Usuarios que ya existían:** la migración `V4VerificacionCorreo`
marca `CorreoVerificado = 1` en todos los usuarios que ya estaban en
la base, porque se registraron con la regla anterior (bastaba el
correo institucional). Solo los registros nuevos pasan por el código.
Las cuentas demo del Seed (admin, Ana, Carlos) también nacen
verificadas, así su login sigue funcionando igual.

**Frontend:** tras el registro o tras un login 403
`CORREO_NO_VERIFICADO`, la app muestra la pantalla de verificación
dentro de la misma tarjeta de auth (mismo diseño Stitch): input de
6 dígitos, botón "Verificar y entrar", "Reenviar código" con cuenta
atrás de 60 s y "Volver al inicio de sesión". Al verificar con éxito,
guarda el token y lleva a buscar viajes. En **Perfil → credencial**,
debajo del correo, aparece el sello verde **"✓ Correo verificado"**
(el dato viene de `GET /api/usuarios/yo`, campo `correoVerificado`).

## Diseño Stitch — UTTT Mobility Pulse

Noviembre 2026. Rediseño visual completo de la PWA siguiendo el proyecto
de Stitch "UTTT Mobility Pulse" (9 pantallas + nodo de sistema de diseño),
sin cambiar ninguna función: todo lo que funcionaba sigue funcionando
igual (login, búsqueda, detalle, publicar, mis viajes, chat SignalR,
credencial, foto, pasajeros, admin). Solo cambió el aspecto. El service
worker subió a `cardi-raite-v4` para que la app instalada reciba el
nuevo diseño (hay que borrar la caché o reinstalar la PWA si se ve el
diseño viejo).

**Tokens exactos (variables `:root` en `wwwroot/styles.css`):**

| Uso | Variable | Color |
|---|---|---|
| Azul marino (héroes, franjas, pestaña activa) | `--azul-marino` | #0B3D66 |
| Azul vivo UTTT (CTA, enlaces, navegación activa) | `--azul-uttt` | #2275D7 |
| Azul CTA (hover de botones) | `--azul-cta` | #005DB6 |
| Dorado UTTT (insignias, pasos activos, avisos) | `--dorado` | #FED136 |
| Dorado claro (fondos de aviso) | `--dorado-claro` | #FFF0CB |
| Azul claro (fondos informativos) | `--azul-claro` | #E9F1FF |
| Azul chip (píldoras) | `--azul-chip` | #ECF0FF |
| Fondo de pantallas | `--fondo` | #F8FAFC |
| Texto principal / secundario | `--texto` / `--texto-sec` | #1F2937 / #6D7888 |
| Éxito / advertencia / error | `--exito` / `--advertencia` / `--error` | #1E9E6A / #D97706 / #DC2626 |

**Tipografías:** Sora (titulares y etiquetas en mayúsculas) e Inter
(cuerpo), cargadas de Google Fonts en `index.html` con fallback a
`system-ui` si no hay internet. Tarjetas blancas radio 18px con sombra
suave; botones CTA azules de ancho completo radio 14px (hover #005DB6);
línea de ruta con punto azul en origen y dorado en destino; navegación
inferior fija de 5 ítems (Publicar central con icono + en círculo azul).

**Pantalla por vista:**
- **Login:** píldoras "Comunidad Universitaria UTTT" y "SIA Seguro",
  tarjeta con auto y "Cardi Raite", franja "Credencial Digital UTTT ·
  2024-2025", campos con icono y ojo mostrar/ocultar, botón "Entrar →",
  tarjeta amarilla "Acceso con Red UTTT" y pie con 3 mini-ítems. Sin
  navegación inferior. El enlace "¿Olvidaste tu contraseña?" explica
  que hay que pedir ayuda en Servicios Escolares (aún no hay
  recuperación automática).
- **Registro:** "← Volver atrás", píldora "Comunidad UTTT", tarjeta
  "Identidad Halcón", las 5 carreras como radio-opciones (la elegida se
  guarda en el campo Carrera), medidor de fuerza de contraseña
  (débil/buena/segura según longitud y número, coherente con la regla
  de 8 caracteres + número), checkbox del Código de Conducta y botón
  "Crear mi cuenta →".
- **Buscar:** héroe azul marino con "¡Hola, {nombre}!" y tarjeta de
  búsqueda dentro (origen, botón intercambiar ruta, destino, fecha y
  "Buscar raite"), 5 chips de rutas frecuentes que rellenan y buscan,
  favoritos y aviso "Viajes 100% institucionales — Solo cuentas
  @uttt.edu.mx pueden compartir raites". En resultados: "N viajes · N
  conductores activos" (conductores distintos en esos resultados) y
  tarjetas con auto y placas, precio "$35 MXN / lugar" y botón
  "Ver y reservar →".
- **Detalle:** insignia "Ruta activa UTTT" + fecha, fila hora de salida
  / aporte, línea de tiempo con "Punto de encuentro" y "Destino campus",
  franja azul marino "Credencial del conductor · Cuenta institucional
  @uttt.edu.mx", tarjeta del conductor, tarjeta del auto, asientos con
  etiquetas (Chofer / Ocupado / Tú), total a pagar al abordar, botón
  "Solicitar N lugar(es) ($X MXN)" + Compartir y Contactar, y toast
  real tras solicitar ("¡Solicitud enviada! … Punto: … · Hora: … ·
  Pago en efectivo: $X MXN").
- **Publicar:** stepper de 5 pasos (check azul los hechos, amarillo el
  actual) + "Paso final: Validación de Raite · 5 de 5". El resumen del
  paso 5 es la tarjeta "Resumen de Raite Halcón" con folio provisional
  #RTE-XXXX (4 dígitos del borrador), turno (Matutino/Vespertino/
  Nocturno según la hora), rejilla vehículo/capacidad, aportación sobre
  amarillo y recaudación estimada (aportación × lugares) sobre azul
  marino, nota del compromiso solidario y botones "Publicar viaje" y
  "Modificar datos". Al publicar, el aviso usa el folio real #RTE-{id}.
  El asistente sigue funcionando igual (misma lógica y validaciones).
- **Mis viajes:** "Modo Conductor" cuando aplica, pestañas "Próximos N"
  y "Pasados N" con contadores reales (se mantienen "Como conductor" y
  "Como pasajero"), tarjeta con chip "Confirmado · Salida en X horas",
  "Raite #UT-{id}", horario, auto, "N lugares libres — Visible en la
  lista de búsqueda" + píldora "Disponible", botones Editar/Cancelar y
  pasajeros con botones Chat y Llamar (tel:). Nota del reglamento de
  5 minutos de tolerancia al pie.
- **Chat:** sub-cabecera con los datos reales del viaje, estado real de
  SignalR ("En línea · Grupo del viaje (N alumnos)" o "Sin conexión —
  actualizando cada 15 s"), banner azul marino "Chat seguro UTTT",
  separador de fecha real ("HOY • VIERNES" o la fecha del primer
  mensaje), burbujas blancas a la izquierda con avatar y nombre y
  azules propias a la derecha con doble check, banner amarillo con el
  monto real ("Recuerda llevar los $35 exactos en efectivo al
  abordar."), tarjeta "Punto de encuentro: {origen}" y respuestas
  rápidas que escriben el mensaje en el campo. El envío y la recepción
  en tiempo real con SignalR no cambiaron.
- **Perfil:** credencial como tarjeta principal (franja azul marino con
  el nombre de la universidad, foto con sello amarillo "VÁLIDA" y
  píldora azul "ACTIVA", campos con etiqueta, píldora azul marino con
  el rol real, "Vigencia Oficial: Ciclo Escolar 2024 - 2025", código de
  barras con "UTTT-CARDENAL-{matricula}-VAL" y fila "Cuenta institucional
  @uttt.edu.mx activa"). Debajo, 3 tarjetas de estadística con datos
  reales (viajes como conductor, calificación promedio, viajes como
  pasajero) y sección "Gestión Universitaria" (editar perfil, mis
  vehículos con datos reales, rutas habituales con el número real de
  favoritas). Botón "Cerrar sesión institucional" y pie
  "Cardi Raite v2.4 · Red de Movilidad UTTT". El editor de perfil y la
  subida de foto siguen funcionando igual.
- **Admin:** H1 "Panel de Validación" (el diseño traía por error
  "Detalle Del Viaje"), etiqueta "Control Escolar y Movilidad",
  insignia "Admin: Serv. Escolares", 3 tarjetas reales
  (viajes publicados, conductores por validar, reportes pendientes),
  filtro de campus ("Campus Central Tula" seleccionada; "U.A.
  Tezontepec" deshabilitada porque no hay datos de esa unidad),
  "Conductores por aprobar" con contador real y píldora "Actualizado",
  tarjeta por conductor con banda azul marino "MATRÍCULA: {matricula}"
  y botones Rechazar/Aprobar (con toast "Acción ejecutada
  correctamente"), y al pie "Registro de Seguridad — Bitácora Oficial"
  con el conteo real de reportes. Se mantienen las secciones de
  reportes y usuarios (suspender/reactivar).

**Decisiones tomadas sobre las inconsistencias del diseño (la
especificación completa está en
`docs/Diseno_Stitch_UTTT_Mobility_Pulse.md`):**
- La conductora es "Ana López García" (nombre real de los datos demo),
  no "Ana López" a secas; las placas del Versa son las reales (ABC123A),
  no las tres distintas que trae el diseño.
- La API **no** devolvía la matrícula ni la carrera del conductor en el
  detalle del viaje, ni la carrera en los mensajes del chat, ni la
  carrera/matricula en la lista de reservas de un viaje
  (`GET /api/reservas/viaje/{id}`), ni la carrera en conductores
  pendientes. **Actualización 2026-11-07: ya se añadieron esos 4 campos al
  backend** (detalle, `MensajeDto.RemitenteCarrera`, reservas por viaje y
  `ConductorPendienteDto.Carrera) y el frontend ya los muestra: la franja
  del detalle dice "MATRÍCULA: {matricula}", la tarjeta del conductor
  muestra su carrera, las burbujas del chat muestran "nombre · carrera",
  las solicitudes muestran matrícula y carrera, y la tarjeta de admin
  muestra la carrera. Sin inventar nada: son los datos reales del usuario.
- No se inventó duración del viaje ("35 min aprox."), ni "Aire
  acondicionado / Maletero", ni "8 conductores activos" como cifra fija,
  ni el ahorro en traslados ($1,470), ni "Validada por Control Escolar"
  ni "Validación biométrica": donde el diseño afirmaba una validación
  oficial, la app dice lo que sí verifica ("Identidad verificada con
  correo institucional UTTT", "Cuenta institucional @uttt.edu.mx
  activa"). El conteo de participantes del chat es exacto para el
  conductor (lista de pasajeros) y para el pasajero es quienes han
  escrito + conductor + yo.
- El folio del resumen de publicar es provisional (4 dígitos) hasta que
  el viaje existe; al publicar se muestra el folio real #RTE-{id}.
- El enlace "Ver mapa" de rutas frecuentes no se incluyó (no hay datos
  de mapa); la respuesta rápida "Enviar ubicación actual" tampoco (no
  hay GPS en v1, según el PDF).

## Secretos (User Secrets)

Los secretos **nunca** van en `appsettings.json` ni en Git. En desarrollo
se guardan con User Secrets de Visual Studio (solo existen en tu PC).
Desde la carpeta del proyecto (`src/CardiRaite.Api/`), en terminal:

```bash
dotnet user-secrets set "Jwt:Key" "una-clave-larga-aleatoria-de-al-menos-32-caracteres"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=TU_INSTANCIA;Database=CardiRaiteDb;Trusted_Connection=True;TrustServerCertificate=True"
```

En Visual Studio también se puede: clic derecho en el proyecto →
**Administrar secretos de usuario**. Lo que pongas ahí tiene prioridad
sobre `appsettings.json` y `appsettings.Development.json`, y solo aplica
en Development. En producción la clave JWT debe venir de variables de
entorno o Key Vault, medir al menos 32 caracteres y NO ser la de ejemplo:
si no es así, la app no arranca (ver la guarda en `Program.cs`).

**Nueva regla de contraseña (Fase 0):** mínimo **8 caracteres y al menos
un número** (antes: mínimo 6). Las cuentas demo ya la cumplen:
`Admin123*`, `Ana123*` y `Carlos123*`. Si un alumno intenta registrarse
con una contraseña más corta o sin número, el servidor la rechaza con
un mensaje en español.

## Cuentas de demostración (solo local — cambiar antes de mostrarlo fuera)
Carlos123*
| Usuario | Correo | Contraseña | Rol |
|---|---|---|---|
| Administrador | admin@uttt.edu.mx | Admin123* | Administrador |
| Ana (conductora) | ana.lopez@uttt.edu.mx | Ana123* | Conductor aprobado |
| Carlos | carlos.perez@uttt.edu.mx | Carlos123* | Pasajero |

La demo siembra también 1 vehículo aprobado (Nissan Versa, placas ABC123A)
y 2 viajes futuros de Ana (uno recurrente Campus UTTT → Tula de Allende y
otro Tepeji → Campus UTTT, con una reserva de Carlos).

## Diseño

La PWA busca verse bonita, institucional, única, orgánica, genuina,
confiable e intuitiva — no una plantilla genérica gris.

**Paleta y tipografías (desde noviembre 2026):** el sistema de diseño
completo es el de Stitch "UTTT Mobility Pulse", documentado arriba en
la sección "Diseño Stitch — UTTT Mobility Pulse" (tokens exactos,
Sora + Inter, tarjetas radio 18px, CTA azul). La paleta anterior
(azul #0B3D66, teal #0E7C6B, ámbar #F2A93B) quedó sustituida por los
tokens de Stitch; el teal y el ámbar ya no se usan.

El `theme_color` del `manifest.json` y el `meta theme-color` del
`index.html` usan el mismo azul #0B3D66, así la app se ve coherente
al instalarla.

**Para cambiar un color, cambia una sola línea** en `:root` de
`wwwroot/styles.css` y se actualiza en toda la app. Si cambias el azul
principal, cambia también `theme_color` en `manifest.json` y el
`meta name="theme-color"` en `index.html` para que coincidan.

Otros detalles de diseño: tipografía del sistema (`system-ui`), mobile-first
con tarjetas grandes de viaje (ruta, fecha/hora grande, lugares con puntitos
y barra, aportación destacada, iniciales y estrellas del conductor),
navegación inferior fija (Buscar, Publicar, Mis viajes, Perfil), bordes
redondeados de 16-20px, sombras suaves, estados vacíos amables en español
sencillo y badges de confianza (“Conductor verificado”, “Pase UTTT validado”).
El logo es un SVG propio (auto + ruta con puntos) en `wwwroot/icon.svg`,
sin emojis como logo. Accesibilidad: botones de mínimo 44px de alto,
foco visible y contraste AA.

## Estructura

```
CardiRaite.sln
src/CardiRaite.Api/
  Controllers/   Auth, Usuarios, Conductores, Viajes, Reservas,
                 Calificaciones, Reportes, Notificaciones, Admin
  Hubs/          CardiRaiteHub.cs (tiempo real con SignalR)
  Data/          CardiRaiteDbContext.cs (+ seed de demostración)
  Dtos/          AuthDtos, ViajeDtos, ReservaDtos, ConductorDtos
  Middlewares/   ManejadorErroresMiddleware.cs (errores uniformes)
  Migrations/    Inicial, V2BlaBlaCar, V3Credencial (Carrera),
                 V4VerificacionCorreo (código de 6 dígitos)
  Models/        Usuario, Vehiculo, Viaje, Reserva, Calificacion,
                 Reporte, Notificacion, Enums, VerificacionCorreo
  Services/      JwtService.cs, EmailService.cs (código por SMTP)
  Validators/    FluentValidation (registro, viaje, reserva, etc.)
  wwwroot/       index.html, styles.css, app.js, manifest.json, sw.js, icon.svg
  Program.cs     DbContext, JWT, Swagger, CORS, PWA estática, seed
  appsettings.json / appsettings.Development.json  (ejemplos, sin secretos reales)
```

## Qué queda pendiente

- Confirmar con la UTTT el dominio exacto del correo institucional
  (hoy `uttt.edu.mx` por defecto) y el formato real del pase de estacionamiento.
- Probar el flujo completo con SQL Server real en Windows (en este entorno
  Linux solo se verificó que el proyecto **compila**; no hay SQL Server aquí).
- Generar la migración inicial (`Add-Migration Inicial`) en Visual Studio.
- Cambiar las contraseñas demo y la clave JWT antes de cualquier demo pública.
- Más adelante (NO ahora): desplegar la API y la base en Azure, y valorar
  notificaciones push y GPS en tiempo real para versiones posteriores.
