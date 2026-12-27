#!/usr/bin/env bash
# Compose shortcut for TOEIC Space (main):  /opt/toeicspace-main/compose.sh ps | logs --tail 100 identity-api | ...
# Start or stop services BY NAME. Never `down -v` (deletes the database volume), never `--profile full`
# (it would also start the six per-service DB containers of the base file, which this host does not use).
set -Eeuo pipefail
ROOT=/opt/toeicspace-main
export MAIN_IMAGE_TAG=${MAIN_IMAGE_TAG:-$(cat "$ROOT/state/current_tag" 2>/dev/null || echo latest)}
exec docker compose -p toeicspace-main --project-directory "$ROOT/app" --env-file "$ROOT/.env" \
  -f "$ROOT/app/docker-compose.yml" -f "$ROOT/docker-compose.server.yml" "$@"
