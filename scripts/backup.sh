#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT_DIR"

if [[ ! -f .env ]]; then
  echo "Error: falta el archivo .env en $ROOT_DIR" >&2
  exit 1
fi

set -a
source .env
set +a

BACKUP_DIR="${BACKUP_DIR:-$ROOT_DIR/backups}"
RETENTION_DAYS="${BACKUP_RETENTION_DAYS:-14}"
TIMESTAMP="$(date -u +%Y%m%dT%H%M%SZ)"

mkdir -p "$BACKUP_DIR"

DB_BACKUP_FILE="$BACKUP_DIR/db_${POSTGRES_DB:-inventario_qr}_${TIMESTAMP}.dump"
UPLOADS_BACKUP_FILE="$BACKUP_DIR/uploads_${TIMESTAMP}.tar.gz"

echo "Generando backup PostgreSQL en $DB_BACKUP_FILE..."
docker compose -f compose.yml exec -T db \
  pg_dump -U "${POSTGRES_USER:-inventario_user}" -d "${POSTGRES_DB:-inventario_qr}" -Fc \
  > "$DB_BACKUP_FILE"

if [[ ! -s "$DB_BACKUP_FILE" ]]; then
  echo "Error: el backup de PostgreSQL resultó vacío" >&2
  rm -f "$DB_BACKUP_FILE"
  exit 1
fi

echo "Respaldando volumen uploads_data en $UPLOADS_BACKUP_FILE..."
VOLUME_NAME="$(docker compose -f compose.yml ps -q api | xargs -r docker inspect --format '{{range .Mounts}}{{if eq .Destination "/app/uploads"}}{{.Name}}{{end}}{{end}}')"
if [[ -n "$VOLUME_NAME" ]]; then
  docker run --rm \
    -v "${VOLUME_NAME}:/source:ro" \
    -v "${BACKUP_DIR}:/backup" \
    alpine:3.20 \
    tar -czf "/backup/$(basename "$UPLOADS_BACKUP_FILE")" -C /source .
else
  echo "Aviso: no se encontró el volumen uploads_data montado en un contenedor activo; se omitió el archivo de uploads."
fi

echo "Eliminando backups con más de $RETENTION_DAYS días..."
find "$BACKUP_DIR" -type f \( -name 'db_*.dump' -o -name 'uploads_*.tar.gz' \) -mtime +"$RETENTION_DAYS" -delete

echo "Backup completado:"
ls -lh "$DB_BACKUP_FILE"
[[ -f "$UPLOADS_BACKUP_FILE" ]] && ls -lh "$UPLOADS_BACKUP_FILE" || true
