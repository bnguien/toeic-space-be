#!/usr/bin/env bash
# TOEIC Space (main) frontend deploy: publish a Vite build as a new release and switch `current` atomically.
#
#   /opt/toeicspace-main/deploy-frontend.sh <git-sha | sha-xxxxxxx>
#
# Upload ONE of these first:
#   incoming/fe-dist-<short-sha>.tar.gz   contents of dist/ (built by CI)        -> published as is
#   incoming/fe-<short-sha>.tar.gz        git archive of the commit              -> built here in node:22-alpine
set -Eeuo pipefail

ROOT=/opt/toeicspace-main
WWW=/var/www/toeicspace-main
KEEP_RELEASES=5

log() { printf '%s [deploy-fe] %s\n' "$(date -u +%FT%TZ)" "$*"; }
die() { log "ERROR: $*"; exit 1; }

[[ $# -eq 1 ]] || { echo "usage: $0 <git-sha|sha-xxxxxxx>" >&2; exit 2; }
ARG=${1#sha-}
[[ $ARG =~ ^[0-9a-f]{7,40}$ ]] || die "expected a git sha, got '$ARG'"
SHORT=${ARG:0:7}

cd "$ROOT"
mkdir -p state incoming "$WWW/releases"
exec 9>"$ROOT/state/deploy-frontend.lock"
flock -n 9 || die "another frontend deploy is running"

RELEASE="$WWW/releases/$(date -u +%Y%m%dT%H%M%SZ)-$SHORT"
WORK=$(mktemp -d "$ROOT/incoming/fe-build.XXXXXX")
trap 'docker run --rm -v "$WORK":/w alpine:3 sh -c "rm -rf /w/* /w/.[!.]*" >/dev/null 2>&1 || true; rm -rf "$WORK"' EXIT

if [[ -f incoming/fe-dist-$SHORT.tar.gz ]]; then
  mkdir -p "$WORK/dist"
  tar -xzf "incoming/fe-dist-$SHORT.tar.gz" -C "$WORK/dist"
  rm -f "incoming/fe-dist-$SHORT.tar.gz"
elif [[ -f incoming/fe-$SHORT.tar.gz ]]; then
  log "building $SHORT in node:22-alpine"
  tar -xzf "incoming/fe-$SHORT.tar.gz" -C "$WORK"
  # Same install step as the repository Dockerfile (lightningcss needs its musl binary on Alpine).
  docker run --rm --memory 2g --cpus 2 -v "$WORK":/app -w /app -e CI=1 -e VITE_API_BASE_URL= node:22-alpine sh -ec '
    npm ci --no-audit --no-fund
    node -e "require(\"lightningcss\")" || npm install --no-save --ignore-scripts --no-audit --no-fund \
      lightningcss-linux-$(node -p process.arch)-musl@$(node -p "require(\"./node_modules/lightningcss/package.json\").version")
    npm run build
    chown -R '"$(id -u):$(id -g)"' dist'
  rm -f "incoming/fe-$SHORT.tar.gz"
else
  die "upload incoming/fe-dist-$SHORT.tar.gz or incoming/fe-$SHORT.tar.gz first"
fi
[[ -f $WORK/dist/index.html ]] || die "build has no index.html"

mkdir -p "$RELEASE"
cp -a "$WORK/dist/." "$RELEASE/"
chmod -R a+rX "$RELEASE"
ln -sfn "$RELEASE" "$WWW/current.tmp" && mv -Tf "$WWW/current.tmp" "$WWW/current"
echo "$(date -u +%FT%TZ) $(basename "$RELEASE") ok" >> state/frontend-history.log
log "published $(basename "$RELEASE")"

ls -1dt "$WWW"/releases/*/ | tail -n +$((KEEP_RELEASES + 1)) | xargs -r rm -rf
log "done"
