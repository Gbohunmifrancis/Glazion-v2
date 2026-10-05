#!/bin/sh
# One-off DB move job, run as a temporary Railway service on the private network.
#   STEP=preflight  read-only report on OLD_DATABASE_URL
#   STEP=migrate    dump OLD into NEW as schema "legacy", apply main's schema, copy (OLD is only read)
# The service sleeps afterwards so it never restarts into a second run.
set -eu

finish() {
    echo "== job finished (exit $1); delete this service when done"
    exec sleep infinity
}

old_sql() { psql "$OLD_DATABASE_URL" -v ON_ERROR_STOP=1 -At "$@"; }

preflight() {
    echo "== preflight (read only)"
    old_sql -c "select 'server: pg ' || current_setting('server_version') || ', database ' || current_database() || ', size ' || pg_size_pretty(pg_database_size(current_database()))"
    old_sql -c "select 'schemas: ' || string_agg(nspname, ', ' order by nspname) from pg_namespace where nspname not like 'pg\_%' and nspname <> 'information_schema'"
    old_sql -c "select 'migration: ' || \"MigrationId\" from glazion.\"__EFMigrationsHistory_Glazion\" order by 1"
    old_sql -c "select 'users: ' || count(*) || ' (admins ' || count(*) filter (where \"Role\" = 'Admin') || ', statuses ' || coalesce((select string_agg(s, ', ') from (select \"AccountStatus\" || '=' || count(*) s from glazion.\"Users\" group by \"AccountStatus\") x), '-') || ')' from glazion.\"Users\""
    old_sql -c "select 'recipes: ' || count(*) || ' (active ' || count(*) filter (where \"IsActive\") || ')' from glazion.\"Recipes\""
    old_sql -c "select 'capture codes: ' || count(*) || ' (active ' || count(*) filter (where \"IsActive\") || '), code-recipe links: ' || (select count(*) from glazion.\"CodeRecipes\") from glazion.\"CaptureCodes\""
    old_sql -c "select 'uploads: ' || count(*) from glazion.\"Uploads\""
    old_sql -c "select '  upload status ' || \"Status\" || ': ' || count(*) from glazion.\"Uploads\" group by \"Status\" order by 1"
    old_sql -c "select 'completed uploads needing re-ingest in main: ' || count(*) from glazion.\"Uploads\" where \"Status\" in ('Uploaded', 'Validating', 'NeedsReview', 'Approved', 'Indexing', 'Indexed')"
    old_sql -c "select 'refresh tokens: ' || count(*) || ', audit events: ' || (select count(*) from glazion.\"AuditEvents\") from glazion.\"RefreshTokens\""
}

migrate() {
    : "${NEW_DATABASE_URL:?NEW_DATABASE_URL is required for STEP=migrate}"
    if [ "$NEW_DATABASE_URL" = "$OLD_DATABASE_URL" ]; then echo "refusing: NEW_DATABASE_URL equals OLD_DATABASE_URL"; return 1; fi
    existing=$(psql "$NEW_DATABASE_URL" -At -c "select count(*) from pg_namespace where nspname in ('glazion', 'legacy')")
    if [ "$existing" != "0" ]; then echo "refusing: the new database already has a glazion or legacy schema"; return 1; fi

    preflight
    echo "== dump old schema glazion (read only on the old database)"
    pg_dump -Fc -n glazion -f /tmp/legacy.dump "$OLD_DATABASE_URL"
    echo "== restore into the new database and rename to legacy"
    pg_restore --exit-on-error --no-owner --no-privileges -d "$NEW_DATABASE_URL" /tmp/legacy.dump
    psql "$NEW_DATABASE_URL" -v ON_ERROR_STOP=1 -q -c 'ALTER SCHEMA glazion RENAME TO legacy'
    echo "== apply main's schema"
    psql "$NEW_DATABASE_URL" -v ON_ERROR_STOP=1 -q -f /job/main-schema.sql > /dev/null
    psql "$NEW_DATABASE_URL" -At -c "select 'main migrations applied: ' || count(*) from public.\"__EFMigrationsHistory_Glazion\""
    echo "== copy"
    psql "$NEW_DATABASE_URL" -f /job/copy-legacy.sql
}

case "${STEP:-preflight}" in
    preflight) if preflight; then finish 0; else finish 1; fi ;;
    migrate) if migrate; then finish 0; else finish 1; fi ;;
    *) echo "unknown STEP '${STEP}'"; finish 2 ;;
esac
