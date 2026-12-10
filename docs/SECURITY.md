# Seguridad — InventarioQR

Este documento detalla los controles de seguridad implementados en el código, la infraestructura Docker y los flujos de operación.

---

## 1. Gestión de secretos y configuración

- **Separación estricta:** las credenciales reales de PostgreSQL, la clave de firma JWT y credenciales SMTP viven exclusivamente en `.env` (ignorado por Git en `.gitignore`).
- **Validación al arranque:** `JwtTokenService` y `Program.cs` verifican que `Jwt:SigningKey` tenga al menos **32 bytes** antes de aceptar tráfico.
- **Sin usuarios semilla en producción:**
  - `appsettings.json` y `compose.prod.yml` establecen `SeedDefaultUsers = false` y `SeedSampleData = false`.
  - `DatabaseSeeder` bloquea explícitamente la creación de cuentas de demostración si `IHostEnvironment.IsProduction()` es `true`.
- **Frontend:** los accesos rápidos de desarrollo en `LoginPage.tsx` solo se compilan cuando `import.meta.env.DEV` es `true` (ausentes en el build de producción Nginx).

---

## 2. Autenticación, sesiones y fuerza bruta

- **Access Token (JWT HS256, 15 min):**
  - El frontend (`web/src/lib/api.ts`) almacena el JWT **únicamente en memoria**, nunca en `localStorage` ni `sessionStorage`, reduciendo la superficie de exfiltración ante XSS.
- **Refresh Token rotatorio en cookie `HttpOnly` (`inv_refresh`):**
  - Cookie con `HttpOnly = true`, `SameSite = Lax`, `Path = /api/v1/auth` y `Secure = Request.IsHttps`.
  - En base de datos solo se persiste el hash **SHA-256** (`refresh_tokens.token_hash`), nunca el token en texto plano.
  - **Detección de reuso:** si se presenta un refresh token ya revocado, `AuthController.Refresh` revoca inmediatamente todos los refresh tokens activos del usuario, registra `RefreshTokenReuseDetected` en `audit_logs` y responde `401 Unauthorized`.
- **Bloqueo de cuenta (Lockout):** ASP.NET Identity bloquea la cuenta durante **15 minutos** tras **5 intentos fallidos** consecutivos (`423 Locked`).
- **Rate Limiting por IP:**
  - `/api/v1/auth/login`: política estricta (`login`, por defecto 15 req/min/IP → `429 Too Many Requests`).
  - `/api/v1/assets/public/{publicCode}`: política `public-qr` (60 req/min/IP).
  - Configurado con `UseForwardedHeaders` para resolver la IP real detrás de Caddy.

---

## 3. Autorización (RBAC) y privacidad en QR

| Capacidad | Anónimo | `Consulta` | `Tecnico` | `Encargado` | `Admin` |
|---|---|---|---|---|---|
| Ver vista mínima pública `/api/v1/assets/public/{code}` | Sí | Sí | Sí | Sí | Sí |
| Leer inventario, QR, historiales, notificaciones | No (`401`) | Sí | Sí | Sí | Sí |
| Registrar mantenimientos y subir adjuntos | No | No (`403`) | Sí | Sí | Sí |
| Crear/editar/eliminar activos, catálogos, planes, garantías | No | No (`403`) | No (`403`) | Sí | Sí |
| Asignar y registrar devoluciones | No | No (`403`) | No (`403`) | Sí | Sí |
| Administrar usuarios, evaluar alertas y panel `/hangfire` | No | No (`403`) | No (`403`) | No (`403`) | Sí |

- **Mínima exposición en QR público:** el endpoint anónimo `/api/v1/assets/public/{publicCode}` devuelve exclusivamente `publicCode`, `internalTag`, `name`, `status` y `contactNotice`; nunca expone `serialNumber`, `purchaseCost`, `supplier`, `notes` ni el responsable asignado.
- **Dashboard de Hangfire (`/hangfire`):** protegido mediante `AdminHangfireAuthorizationFilter` después de `UseAuthentication` / `UseAuthorization`.

---

## 4. Validación de archivos, entradas y cabeceras HTTP

- **Adjuntos (`FileValidator` + `LocalFileStorage`):**
  - Lista blanca de extensiones: `.jpg`, `.jpeg`, `.png`, `.webp`, `.pdf` (rechaza `.html`, `.svg`, `.exe`, scripts).
  - Límite de tamaño: 10 MB por archivo (15 MB límite multipart global).
  - **Verificación de magic bytes:** valida firma binaria real contra la extensión y el MIME declarado (bloquea archivos disfrazados).
  - **Almacenamiento seguro:** guardado fuera de `wwwroot` (`/app/uploads`) con nombre aleatorio `{guid}{ext}`, validación de *path traversal* (`Path.GetFullPath`) y descarga autenticada con `Content-Disposition: attachment` y `X-Content-Type-Options: nosniff`.
- **Neutralización de inyección CSV:** al exportar inventario (`AssetService.ExportCsvAsync`), cualquier campo que inicie por `=`, `+`, `-` o `@` se prefija con `'` para evitar ejecución de fórmulas en Excel/LibreOffice.
- **Cabeceras de seguridad (API, Nginx y Caddy):** `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy: camera=(self)` y `Strict-Transport-Security` en producción.
- **Manejo de errores (`ProblemDetails` RFC 7807):** nunca expone *stack traces* ni mensajes internos fuera del entorno `Development`.

---

## 5. Endurecimiento de contenedores

- Tanto `Inventory.Api` (`USER $APP_UID`) como `web` (`nginxinc/nginx-unprivileged:1.27-alpine`) se ejecutan sin privilegios `root`.
- En `compose.yml` y `compose.prod.yml`, PostgreSQL (`db`) permanece aislado en la red interna `app_net` sin publicar el puerto `5432` al host.
