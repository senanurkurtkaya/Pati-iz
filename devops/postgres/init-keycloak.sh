#!/bin/sh
# Keycloak için ayrı rol ve veritabanı. Tekrar çalıştırmak güvenlidir; mevcut volume'larda da çalışır
# (/docker-entrypoint-initdb.d yalnız ilk kurulumda çalıştığı için bu iş ayrı bir tek seferlik servistir).
set -eu

psql -v ON_ERROR_STOP=1 \
  -v kc_user="$KEYCLOAK_DB_USER" -v kc_password="$KEYCLOAK_DB_PASSWORD" -v kc_db="$KEYCLOAK_DB_NAME" <<'SQL'
SELECT format('CREATE ROLE %I LOGIN PASSWORD %L', :'kc_user', :'kc_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = :'kc_user') \gexec
SELECT format('ALTER ROLE %I PASSWORD %L', :'kc_user', :'kc_password') \gexec
SELECT format('CREATE DATABASE %I OWNER %I', :'kc_db', :'kc_user')
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = :'kc_db') \gexec
SELECT format('REVOKE ALL ON DATABASE %I FROM PUBLIC', :'kc_db') \gexec
SQL

echo "keycloak veritabanı hazır: $KEYCLOAK_DB_NAME"
