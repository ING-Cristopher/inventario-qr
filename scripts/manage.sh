#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT_DIR"

COMPOSE_DEV=(docker compose -f compose.yml -f compose.dev.yml)
COMPOSE_PROD=(docker compose -f compose.yml -f compose.prod.yml)

usage() {
  cat <<EOF
Uso: ./scripts/manage.sh <comando> [opciones]

Comandos:
  up          Levanta el stack de desarrollo en segundo plano
  up-prod     Levanta el stack de producción en segundo plano
  down        Detiene y elimina los contenedores (conserva volúmenes)
  rebuild     Reconstruye e inicia el stack de desarrollo
  logs [srv]  Muestra logs (opcionalmente de un servicio: api, web, db, proxy, mailpit)
  test        Ejecuta pruebas backend (.NET) y frontend (Vitest + tsc + build)
  backup      Ejecuta respaldo completo de PostgreSQL y uploads_data
  migrate     Aplica migraciones de EF Core contra la BD de desarrollo
  psql        Abre una sesión psql en la base de datos
EOF
}

if [[ $# -lt 1 ]]; then
  usage
  exit 1
fi

CMD="$1"
shift

case "$CMD" in
  up)
    "${COMPOSE_DEV[@]}" up -d --build
    ;;
  up-prod)
    "${COMPOSE_PROD[@]}" up -d --build
    ;;
  down)
    "${COMPOSE_DEV[@]}" down
    ;;
  rebuild)
    "${COMPOSE_DEV[@]}" up -d --build --force-recreate
    ;;
  logs)
    "${COMPOSE_DEV[@]}" logs -f --tail=100 "$@"
    ;;
  test)
    echo "==> Ejecutando pruebas backend (.NET)..."
    dotnet test InventarioQR.sln --configuration Release
    echo "==> Ejecutando pruebas y validaciones frontend..."
    export PATH="$HOME/.nvm/versions/node/v26.13.1/bin:$PATH"
    (cd web && npm run test && npx tsc --noEmit && npm run build)
    ;;
  backup)
    ./scripts/backup.sh
    ;;
  migrate)
    set -a
    source .env
    set +a
    export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=${DB_PORT:-5435};Database=${POSTGRES_DB:-inventario_qr};Username=${POSTGRES_USER:-inventario_user};Password=${POSTGRES_PASSWORD}"
    dotnet tool run dotnet-ef database update --project src/Inventory.Infrastructure --startup-project src/Inventory.Api
    ;;
  psql)
    set -a
    source .env
    set +a
    "${COMPOSE_DEV[@]}" exec db psql -U "${POSTGRES_USER:-inventario_user}" -d "${POSTGRES_DB:-inventario_qr}"
    ;;
  *)
    usage
    exit 1
    ;;
esac
