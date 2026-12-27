#!/usr/bin/env bash
# TOEIC Space (main) backend deploy: build images -> migrate -> up -d -> health check -> rollback on failure.
#
#   /opt/toeicspace-main/deploy.sh <git-sha | sha-xxxxxxx> [--no-migrate] [--no-build]
#
# Upload the matching source first:  git archive --format=tar.gz <sha> > incoming/be-<short-sha>.tar.gz
# Images are built on this host, one at a time, and tagged toeicspace-main/<service>:sha-<short-sha>.
# Rollback by hand: /opt/toeicspace-main/deploy.sh sha-<previous> --no-migrate --no-build   (see README.md)
set -Eeuo pipefail

ROOT=/opt/toeicspace-main
PROJECT=toeicspace-main
SERVICES=(identity-api assessment-api content-api payment-api classroom-api notification-api api-gateway)
INFRA=(mysql redis messagebroker)
MIGRATIONS=(Identity Assessment Content Payment Classroom Notification)
KEEP_RELEASES=3

log() { printf '%s [deploy] %s\n' "$(date -u +%FT%TZ)" "$*"; }
die() { log "ERROR: $*"; exit 1; }

usage() { echo "usage: $0 <git-sha|sha-xxxxxxx> [--no-migrate] [--no-build]" >&2; exit 2; }
[[ $# -ge 1 ]] || usage
ARG=$1; shift
MIGRATE=1; BUILD=1
for opt in "$@"; do
  case "$opt" in
    --no-migrate) MIGRATE=0 ;;
    --no-build) BUILD=0 ;;
    *) usage ;;
  esac
done

ARG=${ARG#sha-}
[[ $ARG =~ ^[0-9a-f]{7,40}$ ]] || die "expected a git sha, got '$ARG'"
SHORT=${ARG:0:7}
TAG=sha-$SHORT

cd "$ROOT"
mkdir -p state incoming src
exec 9>"$ROOT/state/deploy.lock"
flock -n 9 || die "another deploy is running"

compose() {
  docker compose -p "$PROJECT" --project-directory "$ROOT/app" --env-file "$ROOT/.env" \
    -f "$ROOT/app/docker-compose.yml" -f "$ROOT/docker-compose.server.yml" "$@"
}
env_value() { sed -n "s/^$1=//p" "$ROOT/.env" | tail -n1; }
GATEWAY=http://127.0.0.1:$(env_value API_GATEWAY_PORT)

PREV_TAG=$(cat state/current_tag 2>/dev/null || true)
PREV_APP=$(readlink app 2>/dev/null || true)
log "deploying $TAG (current: ${PREV_TAG:-none})"

# ---- 1. Source tree for this commit -------------------------------------------------------------------
SRC_DIR="$ROOT/src/$TAG"
if [[ -f incoming/be-$SHORT.tar.gz ]]; then
  rm -rf "$SRC_DIR.tmp"; mkdir -p "$SRC_DIR.tmp"
  tar -xzf "incoming/be-$SHORT.tar.gz" -C "$SRC_DIR.tmp"
  rm -rf "$SRC_DIR"; mv "$SRC_DIR.tmp" "$SRC_DIR"
  rm -f "incoming/be-$SHORT.tar.gz"
fi
[[ -f $SRC_DIR/docker-compose.yml ]] || die "no source for $TAG: upload incoming/be-$SHORT.tar.gz first"

switch_app() { ln -sfn "$1" "$ROOT/app.tmp" && mv -Tf "$ROOT/app.tmp" "$ROOT/app"; }
switch_app "$SRC_DIR"
restore_app() { [[ -n $PREV_APP ]] && switch_app "$PREV_APP" || true; }

# ---- 2. Images ---------------------------------------------------------------------------------------
export MAIN_IMAGE_TAG=$TAG
images_present() {
  local s; for s in "${SERVICES[@]}"; do docker image inspect "toeicspace-main/$s:$TAG" >/dev/null 2>&1 || return 1; done
}
if (( BUILD )) && ! images_present; then
  log "building images from $SRC_DIR (one at a time to bound memory)"
  for s in "${SERVICES[@]}"; do
    compose build "$s" || { restore_app; die "build of $s failed; services were not touched"; }
  done
fi
images_present || { restore_app; die "images for $TAG are missing (run without --no-build)"; }

# ---- 3. Infrastructure + migrations --------------------------------------------------------------------
compose up -d --wait --wait-timeout 240 "${INFRA[@]}"
if (( MIGRATE )); then
  for area in "${MIGRATIONS[@]}"; do
    log "running EF migrations: $area"
    if ! compose run --rm --no-deps migrations "$area"; then
      restore_app
      die "$area migrations failed; services were not touched (still on ${PREV_TAG:-none})"
    fi
  done
fi

# ---- 4. Start / update the services (by name: the base file's per-service DB containers stay off) ------
compose up -d "${SERVICES[@]}"

# ---- 5. Health check straight at the gateway -----------------------------------------------------------
code() { curl -s -o /dev/null -m 10 -w '%{http_code}' "$@" || true; }
healthy() {
  local c p
  c=$(code -X POST -H 'Content-Type: application/json' -d '{}' "$GATEWAY/identity/api/auth/login")
  [[ $c == 400 || $c == 429 ]] || { echo "identity=$c"; return 1; }
  c=$(code "$GATEWAY/notification/health"); [[ $c == 200 ]] || { echo "notification=$c"; return 1; }
  for p in /assessment/api/v1/tests /classroom/api/v1/classes /content/api/v1/courses /payment/api/v1/orders; do
    c=$(code "$GATEWAY$p"); [[ $c =~ ^[1-4][0-9][0-9]$ ]] || { echo "$p=$c"; return 1; }
  done
  [[ -z $(compose ps --status restarting -q "${SERVICES[@]}") && -z $(compose ps --status exited -q "${SERVICES[@]}") ]] \
    || { echo "containers"; return 1; }
}
wait_healthy() {
  local reason
  for _ in $(seq 1 36); do
    if reason=$(healthy); then return 0; fi
    sleep 5
  done
  log "health check failed: $reason"
  return 1
}

if wait_healthy; then
  [[ -n $PREV_TAG && $PREV_TAG != "$TAG" ]] && echo "$PREV_TAG" > state/previous_tag
  echo "$TAG" > state/current_tag
  echo "$(date -u +%FT%TZ) $TAG ok" >> state/history.log
  log "deploy of $TAG succeeded"
else
  echo "$(date -u +%FT%TZ) $TAG failed" >> state/history.log
  compose ps
  compose logs --tail 40 "${SERVICES[@]}" | grep -viE 'password|secret|token' | tail -120 || true
  if [[ -n $PREV_TAG && $PREV_TAG != "$TAG" ]]; then
    log "rolling back to $PREV_TAG"
    restore_app
    MAIN_IMAGE_TAG=$PREV_TAG compose up -d "${SERVICES[@]}"
    if wait_healthy; then log "rollback to $PREV_TAG is healthy"; else log "rollback is NOT healthy"; fi
  fi
  die "deploy of $TAG failed"
fi

# ---- 6. Housekeeping: keep the last $KEEP_RELEASES source trees and image tags ---------------------------
mapfile -t keep_tags < <(awk '$3=="ok"{print $2}' state/history.log | tac | awk '!seen[$0]++' | head -n "$KEEP_RELEASES")
keep_tags+=("$TAG")
for dir in src/sha-*; do
  t=${dir#src/}
  [[ " ${keep_tags[*]} " == *" $t "* ]] || rm -rf "$dir"
done
for s in "${SERVICES[@]}"; do
  docker image ls "toeicspace-main/$s" --format '{{.Tag}}' | while read -r t; do
    [[ $t == sha-* && " ${keep_tags[*]} " != *" $t "* ]] && docker image rm "toeicspace-main/$s:$t" >/dev/null 2>&1 || true
  done
done
# Only dangling layers and old BuildKit cache: never `docker system prune`, other projects share this host.
docker image prune -f >/dev/null 2>&1 || true
docker builder prune -f --reserved-space 2GB >/dev/null 2>&1 || docker builder prune -f >/dev/null 2>&1 || true
log "done"
