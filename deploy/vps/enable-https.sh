#!/usr/bin/env bash
# Replace the self-signed origin certificate of toeicspace.dpdns.org with a Let's Encrypt one (root only).
# Run once the DNS records point at this server; renewal then happens through the existing certbot timer.
set -Eeuo pipefail
DOMAINS=(toeicspace.dpdns.org)
[[ ${1:-} == --with-www ]] && DOMAINS+=(www.toeicspace.dpdns.org)
SITE=/etc/nginx/sites-available/toeicspace-main

args=(); for d in "${DOMAINS[@]}"; do args+=(-d "$d"); done
certbot certonly --webroot -w /var/www/letsencrypt --cert-name toeicspace.dpdns.org "${args[@]}" \
  --non-interactive --agree-tos --register-unsafely-without-email --keep-until-expiring \
  --deploy-hook "systemctl reload nginx"

cp -p "$SITE" "$SITE.before-letsencrypt.bak"
sed -i 's#/etc/ssl/toeicspace-main/fullchain.pem#/etc/letsencrypt/live/toeicspace.dpdns.org/fullchain.pem#;
        s#/etc/ssl/toeicspace-main/privkey.pem#/etc/letsencrypt/live/toeicspace.dpdns.org/privkey.pem#' "$SITE"
if nginx -t; then systemctl reload nginx; echo "HTTPS enabled with Let's Encrypt"; else
  cp -p "$SITE.before-letsencrypt.bak" "$SITE"; echo "nginx -t failed; site file restored" >&2; exit 1; fi
