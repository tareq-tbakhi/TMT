#!/bin/sh
# Creates one database and one user per service (each service owns its data), plus Keycloak's. Runs once, on an empty volume.
# Names and passwords go in as psql variables, so a quote in a password cannot break or change the SQL.
set -eu
create() {
  psql -v ON_ERROR_STOP=1 -v name="$1" -v pw="$2" --username "$POSTGRES_USER" --dbname postgres <<'SQL'
CREATE USER :"name" WITH PASSWORD :'pw';
CREATE DATABASE :"name" OWNER :"name";
REVOKE ALL ON DATABASE :"name" FROM PUBLIC;
SQL
}
create keycloak "$KC_DB_PASSWORD"
for service in organizations identity audit sosintake incidents; do
  create "medaigency_$service" "$SERVICE_DB_PASSWORD"
done
