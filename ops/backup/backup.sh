#!/usr/bin/env bash
# Makes a compressed, consistent backup of the HMS database with pg_dump.
#
#   ops/backup/backup.sh [output-directory]
#
# Settings (environment variables):
#   PGHOST, PGPORT, PGDATABASE, PGUSER, PGPASSWORD   where the database is (defaults: localhost, 5432, hms, hms)
#   HMS_DB_CONTAINER   run pg_dump inside this Docker container instead (for the Compose database)
#   KEEP_DAYS          delete backups in the output directory older than this (default 14; 0 keeps all)
#
# The dump uses the database owner, so it includes every hospital (row-level security does
# not apply to the owner) and the data-protection keys that sessions and login challenges use.
# Treat the file as patient data: store it encrypted, off the server, with limited access.
set -euo pipefail

out_dir="${1:-./backups}"
keep_days="${KEEP_DAYS:-14}"
db="${PGDATABASE:-hms}"
user="${PGUSER:-hms}"
stamp="$(date -u +%Y%m%dT%H%M%SZ)"
file="${out_dir%/}/hms-${db}-${stamp}.dump"

mkdir -p "$out_dir"
umask 077 # the backup is readable by its owner only

if [[ -n "${HMS_DB_CONTAINER:-}" ]]; then
  docker exec "$HMS_DB_CONTAINER" pg_dump --format=custom --compress=9 --no-owner --username="$user" --dbname="$db" > "$file"
else
  pg_dump --format=custom --compress=9 --no-owner --host="${PGHOST:-localhost}" --port="${PGPORT:-5432}" --username="$user" --dbname="$db" --file="$file"
fi

# A backup that cannot be read is not a backup: list its contents before calling it done.
if [[ -n "${HMS_DB_CONTAINER:-}" ]]; then
  docker exec -i "$HMS_DB_CONTAINER" pg_restore --list < "$file" > /dev/null
else
  pg_restore --list "$file" > /dev/null
fi

sha256sum "$file" > "$file.sha256"
echo "Backup written: $file ($(du -h "$file" | cut -f1))"

if [[ "$keep_days" -gt 0 ]]; then
  find "$out_dir" -maxdepth 1 -name 'hms-*.dump*' -type f -mtime "+$keep_days" -print -delete
fi
