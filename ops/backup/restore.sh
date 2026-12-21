#!/usr/bin/env bash
# Restores an HMS backup made by backup.sh into an EMPTY database, for a restore drill or
# after a loss. It refuses to touch a database that already has HMS tables.
#
#   ops/backup/restore.sh path/to/hms-....dump
#
# Settings: as for backup.sh (PGHOST, PGPORT, PGDATABASE, PGUSER, PGPASSWORD or HMS_DB_CONTAINER).
# The target database must exist and be empty, and the hms_app role must exist
# (ops/postgres/init creates it on a fresh Compose volume).
set -euo pipefail

file="${1:?Give the backup file to restore.}"
db="${PGDATABASE:-hms}"
user="${PGUSER:-hms}"

if [[ -f "$file.sha256" ]]; then
  sha256sum --check --quiet "$file.sha256"
fi

run_psql() {
  if [[ -n "${HMS_DB_CONTAINER:-}" ]]; then
    docker exec -i "$HMS_DB_CONTAINER" psql --username="$user" --dbname="$db" --tuples-only --no-align "$@"
  else
    psql --host="${PGHOST:-localhost}" --port="${PGPORT:-5432}" --username="$user" --dbname="$db" --tuples-only --no-align "$@"
  fi
}

existing="$(run_psql -c "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'hospitals'")"
if [[ "$existing" != "0" ]]; then
  echo "Refusing to restore: database '$db' already has HMS tables. Restore into a new, empty database." >&2
  exit 1
fi

if [[ -n "${HMS_DB_CONTAINER:-}" ]]; then
  docker exec -i "$HMS_DB_CONTAINER" pg_restore --no-owner --role="$user" --username="$user" --dbname="$db" --exit-on-error < "$file"
else
  pg_restore --no-owner --role="$user" --host="${PGHOST:-localhost}" --port="${PGPORT:-5432}" --username="$user" --dbname="$db" --exit-on-error "$file"
fi

# Ownership was dropped with --no-owner; give the API's role back its rights, as the
# migrations do (row-level security policies came back with the tables).
run_psql -c "GRANT USAGE ON SCHEMA public TO hms_app; GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO hms_app; GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO hms_app; REVOKE UPDATE, DELETE, TRUNCATE ON audit_log FROM hms_app;" > /dev/null

echo "Restored $file into '$db'. Hospitals: $(run_psql -c 'SELECT count(*) FROM hospitals')"
