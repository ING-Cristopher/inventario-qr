# InventarioQR — Control de Inventario y Mantenimiento Preventivo con QR

Sistema **single-tenant** de gestión de activos físicos y mantenimiento preventivo diseñado para empresas medianas, talleres e instituciones. Cada equipo recibe un código QR único que, al escanearse desde el celular, permite consultar su historial técnico, gestionar asignaciones responsables, registrar mantenimientos, adjuntar evidencias y recibir alertas automáticas antes del vencimiento de garantías o revisiones programadas.

Construido con **ASP.NET Core 10**, **PostgreSQL 16**, **Hangfire**, **React + TypeScript + Tailwind CSS (PWA)**, **Caddy** y **Docker Compose** sobre **WSL2 (Linux)**.

---

## Arquitectura

```mermaid
flowchart LR
  QR["Etiqueta QR"] -->|"URL /a/publicCode"| M["Celular / React PWA"]
  M -->|"HTTPS + JWT"| P["Caddy Reverse Proxy"]
  subgraph DOCKER["Docker Compose (WSL2 / Linux)"]
    P -->|"/"| WEB["React PWA (Nginx unprivileged)"]
    P -->|"/api y /hangfire"| API["ASP.NET Core 10 Web API + Hangfire"]
    API --> DB[("PostgreSQL 16")]
    API --> VOL[("Volumen uploads_data")]
    API -->|"SMTP"| MAIL["Mailpit (dev) / SMTP (prod)"]
  end
```

- Más detalles de arquitectura y esquema PostgreSQL en [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).
- Detalles de controles AppSec, RBAC, cookies y contenedores en [docs/SECURITY.md](docs/SECURITY.md).

---

## Estructura del repositorio

```text
.
├── .github/workflows/ci.yml        # Pipeline CI (backend, frontend, Docker)
├── compose.yml                     # Definición base (db, api, web, proxy)
├── compose.dev.yml                 # Desarrollo (Mailpit, puertos locales, AutoMigrate/Seed)
├── compose.prod.yml                # Producción (hardening, límites, sin puerto 5432 expuesto)
├── .env.example                    # Plantilla sin secretos reales
├── docs/
│   ├── ARCHITECTURE.md
│   └── SECURITY.md
├── proxy/
│   ├── Caddyfile.dev
│   └── Caddyfile.prod
├── scripts/
│   ├── manage.sh                   # Ciclo de vida: up, down, logs, test, backup, migrate, psql
│   └── backup.sh                   # Respaldo pg_dump -Fc + tar.gz de uploads_data (retención 14d)
├── src/
│   ├── Inventory.Domain/           # Entidades, enums, invariantes y excepciones
│   ├── Inventory.Application/      # Servicios, DTOs, validadores y FileValidator
│   ├── Inventory.Infrastructure/   # EF Core + Npgsql, Migraciones, Identity, Hangfire, QRCoder, QuestPDF
│   └── Inventory.Api/              # Controladores /api/v1, middlewares, healthcheck y Dockerfile
├── tests/
│   ├── Inventory.UnitTests/        # Pruebas unitarias de dominio, archivos y JWT
│   └── Inventory.IntegrationTests/ # Pruebas E2E con Testcontainers PostgreSQL 16
└── web/                            # Frontend React + TypeScript + Vite PWA + Vitest
```

---

## Puesta en marcha rápida (WSL2 + Docker)

> **Importante:** clone y ejecute este repositorio dentro del sistema de archivos nativo Linux de WSL2 (por ejemplo, `~/projects/inventario-qr`), nunca bajo `/mnt/c/...`.

### 1. Generar `.env` con claves criptográficas aleatorias

```bash
cp .env.example .env
PG_PASS=$(openssl rand -hex 20)
JWT_KEY=$(openssl rand -hex 32)
sed -i -e "s/CAMBIAR_CONTRASENA_SEGURA_AQUI/$PG_PASS/" \
       -e "s/CAMBIAR_CLAVE_JWT_DE_AL_MENOS_48_CARACTERES_ALEATORIOS/$JWT_KEY/" .env
```

> Nunca reutilice claves de ejemplo ni suba el archivo `.env` a Git. En producción, configure `POSTGRES_PASSWORD`, `JWT_SIGNING_KEY` (mínimo 32 bytes), `APP_DOMAIN`, `APP_PUBLIC_BASE_URL` y sus credenciales `SMTP_*`.

### 2. Levantar el stack completo en desarrollo

```bash
chmod +x scripts/manage.sh scripts/backup.sh
./scripts/manage.sh up
```

### Puertos locales de desarrollo

| Servicio | URL / Puerto | Uso |
|---|---|---|
| **Aplicación web (Caddy HTTP)** | `http://localhost:8090` | Punto único de entrada (Frontend + API) |
| **Aplicación web (Caddy HTTPS local)** | `https://localhost:8443` | TLS interno (requerido para cámara móvil) |
| **Mailpit (UI de correos dev)** | `http://127.0.0.1:8025` | Bandeja local para probar alertas por correo |
| **API directa + Scalar OpenAPI** | `http://127.0.0.1:5090/scalar/v1` | Documentación interactiva en desarrollo |
| **PostgreSQL 16 (dev)** | `127.0.0.1:5435` | Acceso local en desarrollo |

---

## Cuentas semilla (solo desarrollo)

Las cuentas de demostración solo se crean cuando `ASPNETCORE_ENVIRONMENT` es `Development` o `Testing` y `SEED_DEFAULT_USERS=true`. **En `Production`, `DatabaseSeeder` bloquea automáticamente la creación de usuarios por defecto.**

| Rol | Correo | Contraseña | Capacidades |
|---|---|---|---|
| **Admin** | `admin@empresa.local` | `Admin123!` | Gestión total, usuarios, auditoría, evaluar alertas y `/hangfire` |
| **Encargado** | `encargado@empresa.local` | `Encargado123!` | Activos, catálogos, asignar/devolver, planes preventivos y garantías |
| **Técnico** | `tecnico@empresa.local` | `Tecnico123!` | Escanear QR, registrar mantenimientos y subir adjuntos |
| **Consulta** | `consulta@empresa.local` | `Consulta123!` | Solo lectura |

---

## Endpoints principales (`/api/v1`)

| Área | Rutas |
|---|---|
| **Salud y Auth** | `GET /health`, `POST /api/v1/auth/login`, `/refresh`, `/logout`, `GET /me`, CRUD `/users` (`Admin`) |
| **Catálogos** | `GET/POST/PUT/DELETE /api/v1/locations`, `/api/v1/categories` |
| **Activos y QR** | `GET /api/v1/assets/public/{code}` (anónimo mínimo), `GET/POST/PUT/DELETE /api/v1/assets`, `GET /by-code/{code}`, `GET /{id}/qr?format=png\|svg`, `POST /qr-batch` (PDF), `POST /import`, `GET /export` |
| **Asignaciones** | `POST /api/v1/assets/{id}/assign`, `POST /return`, `GET /assignments`, `GET /api/v1/assignments/mine` |
| **Mantenimiento y Garantías** | `POST/PUT/DELETE /api/v1/assets/{id}/warranties`, `/maintenance-plans`, `GET/POST /api/v1/assets/{id}/maintenance` |
| **Adjuntos** | `POST /api/v1/assets/{id}/attachments`, `GET/DELETE /api/v1/attachments/{id}` |
| **Panel y Auditoría** | `GET /api/v1/dashboard/summary`, `/upcoming`, `GET /notifications`, `POST /notifications/{id}/read`, `POST /notifications/evaluate` (`Admin`), `GET /api/v1/audit-logs` |

---

## Pruebas reales de escaneo QR desde celular en WSL2

Los navegadores móviles bloquean la cámara (`getUserMedia`) si la página no se sirve por HTTPS:

1. **Túnel HTTPS temporal (recomendado en dev):**
   ```bash
   cloudflared tunnel --url http://localhost:8090
   ```
   Actualice `APP_PUBLIC_BASE_URL` en `.env` con la URL HTTPS del túnel y reinicie `api` (`docker compose -f compose.yml -f compose.dev.yml up -d api`).
2. **Red local (Windows 11):** habilite `networkingMode=mirrored` en `%USERPROFILE%\.wslconfig`, permita el puerto `8443` en el firewall y acceda por `https://<IP-PC>:8443`.

---

## Pruebas automatizadas, operación y producción

```bash
# Ejecutar toda la suite (UnitTests .NET + IntegrationTests PostgreSQL Testcontainers + Vitest + tsc + Vite build)
./scripts/manage.sh test

# Respaldar PostgreSQL (pg_dump -Fc) y volumen uploads_data en ./backups/ (retención 14 días)
./scripts/backup.sh

# Despliegue de producción (sin Mailpit ni puerto 5432 expuesto, AutoMigrate/Seed deshabilitados)
./scripts/manage.sh up-prod
```

### Checklist antes de desplegar en producción
1. Configurar secretos fuertes en `.env` (`POSTGRES_PASSWORD`, `JWT_SIGNING_KEY` >= 32 bytes) y `SEED_DEFAULT_USERS=false`.
2. Configurar `APP_DOMAIN`, `APP_PUBLIC_BASE_URL` (HTTPS) y credenciales SMTP reales.
3. Aplicar migraciones de EF Core explícitamente antes de iniciar la nueva versión de `api` y programar `./scripts/backup.sh` vía `cron`.
