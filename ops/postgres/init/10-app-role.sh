#!/bin/sh
# Runs once, when the PostgreSQL container creates a fresh database volume.
#
# Creates hms_app, the role the API connects as. It is deliberately NOT a superuser and
# NOT the owner of the tables, because PostgreSQL superusers bypass row-level security:
# hospital isolation's second lock only holds for a role like this one.
# Tables are created by migrations running as the owner ($POSTGRES_USER); the default
# privileges below give hms_app read/write access to every table they create.
set -eu

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<EOSQL
CREATE ROLE hms_app LOGIN PASSWORD '${HMS_APP_PASSWORD:-hms_app_local_dev}'
    NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS;
GRANT CONNECT ON DATABASE "$POSTGRES_DB" TO hms_app;
GRANT USAGE ON SCHEMA public TO hms_app;
ALTER DEFAULT PRIVILEGES FOR ROLE "$POSTGRES_USER" IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO hms_app;
ALTER DEFAULT PRIVILEGES FOR ROLE "$POSTGRES_USER" IN SCHEMA public
    GRANT USAGE, SELECT ON SEQUENCES TO hms_app;
EOSQL
