#!/bin/bash
# Runs the whole MEDAIGENCY demo on this Mac: Docker (through Colima), then PostgreSQL, Keycloak, Redis,
# the six services, the gateway and the portal. First run about 10 minutes, then under a minute.
set -euo pipefail
cd "$(dirname "$0")"

if ! command -v docker >/dev/null 2>&1 || ! docker compose version >/dev/null 2>&1; then
  command -v brew >/dev/null 2>&1 || { echo "Homebrew is needed first: https://brew.sh"; exit 1; }
  brew install colima docker docker-compose
  mkdir -p ~/.docker/cli-plugins
  ln -sfn "$(brew --prefix)/opt/docker-compose/bin/docker-compose" ~/.docker/cli-plugins/docker-compose
fi
docker info >/dev/null 2>&1 || colima start --cpu 4 --memory 6

[ -f .env ] || { echo "deploy/.env is missing: copy .env.example to .env and fill every value."; exit 1; }
docker compose up --build -d

echo "Waiting for Keycloak and the portal..."
until curl -sf http://localhost:8080/realms/medaigency >/dev/null && curl -sf http://localhost:4200 >/dev/null; do sleep 5; done
docker compose ps
echo "Ready: http://localhost:4200  (dev users' temporary password: KC_DEV_USER_PASSWORD in deploy/.env)"
open http://localhost:4200
