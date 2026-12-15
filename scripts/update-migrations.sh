#!/usr/bin/env bash
# Apply existing EF Core migrations to local Compose databases.
set -euo pipefail
cd "$(dirname "$0")/.."

usage() {
  echo "Usage: ./scripts/update-migrations.sh [all | identity assessment classroom content payment notification]"
  echo "Default: all services. Pass one or more service names to limit the update."
}

case "${1:-all}" in
  -h|--help) usage; exit 0 ;;
  all) if (( $# > 1 )); then usage >&2; exit 2; fi
       set -- identity assessment classroom content payment notification ;;
esac

services=()
databases=()
for arg in "$@"; do
  name=$(printf '%s' "$arg" | tr '[:upper:]' '[:lower:]')
  case "$name" in
    identity|assessment|classroom|content|payment|notification) ;;
    *) echo "Unknown service: $arg" >&2; usage >&2; exit 2 ;;
  esac
  case " ${services[*]:-} " in *" $name "*) continue ;; esac
  services+=("$name")
  databases+=("$name-db")
done

compose=(docker compose --profile full --profile tools)
echo "Waiting for databases: ${databases[*]}"
"${compose[@]}" up -d --no-recreate --wait --wait-timeout 180 "${databases[@]}"
for name in "${services[@]}"; do
  echo "Applying migrations: $name"
  if ! "${compose[@]}" run --rm --no-deps -T migrations "$name"; then
    echo "Migration failed: $name. Stopping. Earlier updates remain applied." >&2
    exit 1
  fi
done
echo "Up to date: ${services[*]}"
