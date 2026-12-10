# Arquitectura del Sistema — InventarioQR

## 1. Visión general y decisiones de diseño

InventarioQR es un monolito modular **single-tenant** construido bajo **Clean Architecture**, diseñado para ejecutarse íntegramente en contenedores Docker sobre Linux (WSL2 en desarrollo o servidor Linux en producción).

| Decisión | Elección | Justificación |
|---|---|---|
| Modelo de tenencia | Single-tenant | Una empresa u organización única; la estructura interna se modela mediante `Location` jerárquico (sede → edificio → taller/bodega) y departamentos. |
| Motor de base de datos | PostgreSQL 16 | Único motor para datos de negocio, ASP.NET Identity y cola/planificador Hangfire (aislado en esquema `hangfire`). |
| Reverse Proxy | Caddy (`caddy:2-alpine`) | Punto de entrada único (`/`, `/api/*`, `/hangfire*`, `/health*`); provee TLS interno en desarrollo y Let's Encrypt automático en producción para habilitar la cámara móvil (`getUserMedia`). |
| Cola de trabajos | Hangfire + `Hangfire.PostgreSql` | Ejecuta dentro del contenedor `api` sin requerir Redis adicional. |
| Generación QR / PDF | `QRCoder` + `QuestPDF` | Códigos QR con corrección de errores `ECCLevel.Q` (PNG/SVG) e impresión de etiquetas A4 por lote sin dependencias nativas de GDI/System.Drawing. |

---

## 2. Capas del Backend (`src/`)

```text
Inventory.Domain           -> Entidades, enums, excepciones de dominio e invariantes de negocio (cero dependencias externas)
Inventory.Application      -> Contratos (IApplicationDbContext, IFileStorage, IQrCodeService...), DTOs, FluentValidation y casos de uso
Inventory.Infrastructure   -> EF Core + Npgsql (snake_case), Identity, Hangfire, QRCoder, QuestPDF, MailKit, LocalFileStorage, JwtTokenService
Inventory.Api              -> Controladores REST /api/v1, middlewares de seguridad/ProblemDetails, rate limiting, OpenAPI/Scalar y host Hangfire
```

### Reglas e invariantes clave
- **`Asset.EnsureCanBeAssigned()`**: impide asignar equipos en estado `Retired` o `Lost`.
- **`Assignment.Return()`**: impide devolver dos veces una asignación (`ConflictException`) o registrar una devolución anterior a la fecha de entrega.
- **`MaintenancePlan.RecalculateNextDueDate()`**: recalcula automáticamente `NextDueDate = performedDate + IntervalDays` al cerrar un mantenimiento preventivo vinculado.
- **`CatalogService.UpdateLocationAsync()`**: recorre la cadena de ancestros para impedir ciclos circulares en la jerarquía de ubicaciones.

---

## 3. Modelo de datos en PostgreSQL 16

```mermaid
erDiagram
  LOCATION ||--o{ LOCATION : contiene
  ASSET_CATEGORY ||--o{ ASSET : clasifica
  LOCATION ||--o{ ASSET : ubica
  ASSET ||--o{ ASSIGNMENT : tiene
  ASSET ||--o{ WARRANTY : cubre
  ASSET ||--o{ MAINTENANCE_PLAN : programa
  ASSET ||--o{ MAINTENANCE_RECORD : registra
  ASSET ||--o{ ATTACHMENT : adjunta
  ASSET ||--o{ AUDIT_LOG : audita
```

### Características específicas de PostgreSQL aprovechadas
1. **Índice único parcial de asignación activa (`ux_assignments_active_asset`)**:
   ```sql
   CREATE UNIQUE INDEX ux_assignments_active_asset
   ON assignments (asset_id)
   WHERE returned_at IS NULL;
   ```
   Garantiza a nivel de motor relacional que ningún activo pueda tener dos asignaciones abiertas simultáneamente bajo concurrencia (`23505` mapeado a `409 Conflict`).
2. **Idempotencia de alertas (`ux_notifications_dedup`)**:
   Índice único sobre `deduplication_key` (`{plan|warranty}:{entityId}:user:{userId}:{window}:{dueDate:yyyy-MM-dd}`), evitando envíos duplicados al re-ejecutar el evaluador el mismo día.
3. **Auditoría consultable (`audit_logs.changes_json`)**:
   Columna `jsonb` indexada por `asset_id` y `created_at` para rastrear altas, cambios de estado, asignaciones, mantenimientos y eventos de seguridad (`RefreshTokenReuseDetected`).
4. **Control de concurrencia optimista (`xmin`)**:
   Token de fila nativo de PostgreSQL (`RowVersion`) en `assets` mapeado por Npgsql sin añadir columnas físicas redundantes.
5. **Convención `snake_case`**:
   Aplicada de forma uniforme mediante `EFCore.NamingConventions`.

---

## 4. Diseño del QR y PWA (`web/`)

- **Contenido del QR:** el código QR codifica únicamente la URL estable `${APP_PUBLIC_BASE_URL}/a/{publicCode}`, donde `publicCode` es un identificador aleatorio no secuencial de 12 caracteres alfanuméricos sin caracteres ambiguos (`0`, `O`, `1`, `I`). No se embeben datos sensibles en el QR.
- **Doble modo de escaneo:**
  1. Cámara nativa del teléfono abriendo directamente `/a/{publicCode}` (redirige a `/login?returnUrl=...` si el usuario desea gestionar el equipo).
  2. Lector integrado en la PWA (`/scan`) con `html5-qrcode` + búsqueda manual por `publicCode` o `internalTag` si la etiqueta física sufrió desgaste.
- **PWA:** `manifest.webmanifest`, ícono vectorial y Service Worker (`sw.js`) con caché de cáscara estática sin cachear respuestas privadas de `/api/*` ni `/hangfire*`.
