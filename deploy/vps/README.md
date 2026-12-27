# TOEIC Space (main) on the VPS: runbook

```
Cloudflare (toeicspace.dpdns.org, proxied) -> host nginx :80/:443 (server_name match only)
   |- /                 React SPA   /var/www/toeicspace-main/current -> releases/<ts>-<sha>
   `- /identity|/assessment|/classroom|/content|/payment|/notification/ -> 127.0.0.1:15060 (YARP gateway)
                         -> 6 APIs -> one MySQL 8.4 (six databases), RabbitMQ, Redis (docker network only)
```

The VPS also runs the separate LMS project (`toeicspace-lms`, `/opt/toeicspace-lms`, gateway
`127.0.0.1:15050`, nginx `default_server`) and `drivebackup-server`. This project shares nothing with them:
compose project `toeicspace-main`, its own networks, volumes, MySQL, Redis, RabbitMQ, JWT keys and nginx site.

| Path | What |
|---|---|
| `/opt/toeicspace-main/.env` | Production config and secrets (chmod 600, owner `deploy`). |
| `/opt/toeicspace-main/docker-compose.server.yml` | VPS overrides: single MySQL, 127.0.0.1 bind, memory limits, log rotation. |
| `/opt/toeicspace-main/app` | Symlink to the source tree of the running commit (`src/sha-<sha>`). |
| `/opt/toeicspace-main/deploy.sh` | Backend deploy: build, migrate, up, health check, rollback. |
| `/opt/toeicspace-main/deploy-frontend.sh` | Frontend deploy: publish a release, switch `current`. |
| `/opt/toeicspace-main/compose.sh` | `docker compose` with the right project, files and image tag. |
| `/opt/toeicspace-main/backup.sh` | Nightly DB backup (cron `/etc/cron.d/toeicspace-main-backup`, 03:45 UTC). |
| `/opt/toeicspace-main/secrets/bootstrap-admin.txt` | First administrator login (delete after changing the password). |
| `/var/backups/toeicspace-main/` | `<UTC stamp>/<service>.sql.gz` + `env.backup`, 14 days. |
| `/etc/nginx/sites-available/toeicspace-main` | Site; snippets in `/etc/nginx/snippets/toeicspace-main/`. |

```bash
/opt/toeicspace-main/compose.sh ps
/opt/toeicspace-main/compose.sh logs --tail 100 identity-api
/opt/toeicspace-main/compose.sh up -d identity-api      # after editing .env (restart alone does not reload it)
```

Start services by name. Never `down -v` (deletes the database volume) and never `--profile full` (it would also
start the six per-service DB containers of the base compose file, which this host replaces with one `mysql`
service that answers to their host names through network aliases).

## Deploy

Merge into `main` -> `.github/workflows/cd.yml` in each repository runs the full CI and, only when it passes, uploads
the commit and runs the deploy script over SSH as `deploy`. Pull requests run CI alone. `Run workflow` on `main`
redeploys the latest commit. When a change spans both repositories, merge the backend first.

These repositories are public: never commit the server address, `.env` values or keys. Secrets needed in BOTH
repositories (Settings -> Secrets and variables -> Actions, or the `production` environment limited to `main`):

| Secret | Value |
|---|---|
| `MAIN_VPS_HOST` | Server IP address. |
| `MAIN_VPS_USER` | `deploy` |
| `MAIN_VPS_SSH_KEY` | Private key whose public half is in `/home/deploy/.ssh/authorized_keys` (comment `toeicspace-main-cd`). |
| `MAIN_VPS_HOST_KEY` | `<ip> ssh-ed25519 <key>`: the server's `/etc/ssh/ssh_host_ed25519_key.pub`, prefixed with the IP. |

By hand (same thing):

```bash
# backend, from a checkout
git archive --format=tar.gz <sha> | ssh deploy@<vps> "cat > /opt/toeicspace-main/incoming/be-<short>.tar.gz"
ssh deploy@<vps> /opt/toeicspace-main/deploy.sh <sha>
# frontend, from a checkout (built on the VPS), or upload fe-dist-<short>.tar.gz with the contents of dist/
git archive --format=tar.gz <sha> | ssh deploy@<vps> "cat > /opt/toeicspace-main/incoming/fe-<short>.tar.gz"
ssh deploy@<vps> /opt/toeicspace-main/deploy-frontend.sh <sha>
```

`deploy.sh` builds the seven images on the VPS (about 8 minutes cold), runs the EF migrations of all six services
(forward-only), starts the services and checks them through the gateway. A failed migration leaves the running
services untouched; a failed health check rolls back to the previous tag.

## Rollback

```bash
cat /opt/toeicspace-main/state/history.log
/opt/toeicspace-main/deploy.sh sha-<previous> --no-migrate --no-build      # images of the last 3 deploys are kept
ls -1t /var/www/toeicspace-main/releases/                                   # frontend: last 5 releases
ln -sfn /var/www/toeicspace-main/releases/<older> /var/www/toeicspace-main/current.tmp && \
  mv -Tf /var/www/toeicspace-main/current.tmp /var/www/toeicspace-main/current
```

EF migrations are not reverted; restore the pre-deploy backup if old code cannot run on the new schema.

## Backups and restore

```bash
/opt/toeicspace-main/backup.sh                         # ad-hoc backup (root)
/opt/toeicspace-main/compose.sh stop classroom-api     # stop the writer first
gunzip -c /var/backups/toeicspace-main/<stamp>/classroom.sql.gz | docker exec -i toeicspace-main-mysql-1 \
  sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" exec mysql -uroot toeic_space_classroom'
/opt/toeicspace-main/compose.sh up -d classroom-api
```

Copy backups off the VPS regularly; a disk loss takes them too. `env.backup` is a secret.

Dumps taken on Windows have lower-case table names (`lower_case_table_names=1`) and EF Core on Linux needs the
original case: rename the tables after importing such a dump (table names are in the migrations).

## Domain and HTTPS

1. Cloudflare DNS: `A  toeicspace.dpdns.org  <vps>`, Proxied. SSL/TLS mode **Full**.
2. The `:443` server starts with a self-signed certificate, which "Full" accepts. For **Full (strict)** run
   `/opt/toeicspace-main/enable-https.sh` (root) once the record points here: it gets a Let's Encrypt certificate
   through the webroot and switches the site to it. Do not use "Flexible": keep TLS between Cloudflare and here.
3. Google Meet (when used): redirect URI `https://toeicspace.dpdns.org/classroom/api/v1/teachers/me/google-meet/callback`;
   set `GOOGLE_MEET_CLIENT_ID` / `GOOGLE_MEET_CLIENT_SECRET` in `.env`, then `compose.sh up -d classroom-api`.
4. Payment starts with placeholder `SEPAY_BANK`, `SEPAY_ACCOUNT_NUMBER`, `SEPAY_WEBHOOK_API_KEY`; set the real
   ones in `.env`, then `compose.sh up -d payment-api`.

## Where these files come from

Versioned in the backend repository under `deploy/vps/`; CI does not overwrite them on the server. Copy changes
by hand (`nginx -t` before reloading). `build-env.py` builds `.env` once from a developer `.env` (external keys)
plus generated production secrets, and keeps existing secrets when re-run.
