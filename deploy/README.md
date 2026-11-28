# Deploying Housing Scheme Tracker

Every push to `main` builds, tests, scans and publishes the Docker images, deploys them to the production VPS and creates a GitHub Release. The workflow is [`.github/workflows/release.yml`](../.github/workflows/release.yml), and the design is in the TSD, §9.

```
push to main ─► backend tests ─┐
               frontend tests ─┴─► images (build, Trivy scan, push to GHCR) ─► deploy (SSH) ─► GitHub Release v1.0.<run>
```

Pushes that only change Markdown files (such as this guide) do not release.

This guide covers the **one-time set-up** of the VPS and the GitHub secrets, then day-to-day operations.

---

## 1. What you need

- A Linux VPS (these steps use Ubuntu 24.04) with **Docker Engine** and the **Docker Compose plugin** installed ([official guide](https://docs.docker.com/engine/install/ubuntu/)).
- A domain name, for example `app.example.com`, with a DNS **A record** pointing at the VPS. Caddy uses it to get a Let's Encrypt certificate.
- Ports **80** and **443** (TCP, plus 443/UDP for HTTP/3) open to the internet, and SSH open to you and to GitHub Actions.
- Ports 80 and 443 **free on the VPS**: Caddy, in the `proxy` container, must own them. A web server installed on the VPS itself (nginx, Apache) must be stopped first (§2.4).
- `ssh`, `ssh-keygen` and `ssh-keyscan` on your own machine, and optionally the GitHub CLI (`gh`).

---

## 2. Set up the VPS (once)

Run these on the VPS as `root` (or with `sudo`).

### 2.1 Create the deploy user

GitHub Actions signs in as this user. It needs no password and no `sudo`, only Docker.

```bash
adduser --disabled-password --gecos "" deploy
usermod -aG docker deploy
install -d -m 700 -o deploy -g deploy /home/deploy/.ssh
```

> Membership of the `docker` group is equivalent to root access on the VPS. Keep the deploy key safe (§3) and use it for nothing else.

You can use another account instead: put its name in the `PROD_SSH_USER` secret (§4).

### 2.2 Create the application folder

```bash
install -d -m 750 -o deploy -g deploy /opt/hst
install -d -o 1654 -g 1654 /opt/hst/logs/api   # the API container runs as user 1654
```

The workflow copies `docker-compose.yml`, `Caddyfile` and `mongo/init-replica-set.js` into `/opt/hst` on every deploy. It never touches `.env`.

### 2.3 Create the `.env` file

Start from [`.env.example`](../.env.example) and save it as `/opt/hst/.env`:

```bash
sudo -u deploy nano /opt/hst/.env      # paste the contents of .env.example, then edit
chmod 600 /opt/hst/.env
```

Set at least these values:

| Variable | Value |
|---|---|
| `HST_DOMAIN` | Your domain, for example `app.example.com` |
| `GHCR_OWNER` | Your GitHub user or organisation name **in lower case**, for example `pierre-abou-serhal` |
| `HST_VERSION` | Leave as is. The deploy step sets it. |
| `MONGO_ROOT_PASSWORD`, `MONGO_APP_PASSWORD` | Long random values (see below) |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__Mongo` | Keep the value from `.env.example`; it reads `MONGO_APP_PASSWORD` |
| `Operator__ApiKeyHash` | The hash of your operator key (see below) |

Generate the passwords:

```bash
openssl rand -base64 32 | tr -d '/+='    # run once for each password
```

Generate the operator API key (used to create organisations, FSD §10.9) and its hash. **Keep the key itself somewhere safe**: only the hash goes in `.env`.

```bash
key=$(openssl rand -base64 32 | tr -d '/+=')
echo "Operator key (keep safe): $key"
echo "Operator__ApiKeyHash=sha256:$(printf '%s' "$key" | sha256sum | cut -d' ' -f1)"
```

> **Never change `MONGO_ROOT_PASSWORD` or `MONGO_APP_PASSWORD` after the first deploy.** MongoDB stores them on first start. Changing them in `.env` later would stop the API from connecting.

### 2.4 Free ports 80 and 443

Caddy (the `proxy` container) answers on ports 80 and 443 and gets the HTTPS certificate itself, so nothing else on the VPS may listen on them. Check:

```bash
sudo ss -ltnp '( sport = :80 or sport = :443 )'
```

If this lists a program (for example `nginx` or `apache2`), see what it serves before stopping it, because those sites stop working:

```bash
ls /etc/nginx/sites-enabled/          # nginx: the sites it serves
```

Then stop it and keep it from starting again at boot:

```bash
sudo systemctl disable --now nginx    # or apache2
```

Run the `ss` command again: it should list nothing. Containers that publish ports only on `127.0.0.1` (such as databases) are not a problem.

The deploy checks this before starting the containers and stops with a clear message if a port is taken.

---

## 3. Create the deploy SSH key (once)

On **your own machine**, create a key used only by GitHub Actions:

```bash
ssh-keygen -t ed25519 -f hst-deploy -N "" -C "github-actions-deploy"
```

This creates `hst-deploy` (private key, goes into GitHub) and `hst-deploy.pub` (public key, goes on the VPS).

Add the public key to the deploy user on the VPS:

```bash
# on the VPS, as root
cat >> /home/deploy/.ssh/authorized_keys <<'EOF'
<contents of hst-deploy.pub>
EOF
chown deploy:deploy /home/deploy/.ssh/authorized_keys
chmod 600 /home/deploy/.ssh/authorized_keys
```

Record the VPS's host key, so GitHub Actions can be sure it is talking to your server:

```bash
ssh-keyscan -p 22 app.example.com > known_hosts
```

Check the connection works:

```bash
ssh -i hst-deploy deploy@app.example.com "docker version --format '{{.Server.Version}}'"
```

---

## 4. Add the GitHub secrets (once)

In the repository on GitHub: **Settings → Secrets and variables → Actions → New repository secret**.

| Secret | Value | Required |
|---|---|:---:|
| `PROD_HOST` | The VPS host name or IP address, for example `app.example.com` | Yes |
| `PROD_SSH_USER` | The SSH user, for example `deploy` | Yes |
| `PROD_SSH_KEY` | The whole content of the private key file `hst-deploy` | Yes |
| `PROD_SSH_KNOWN_HOSTS` | The whole content of the `known_hosts` file from §3 | Yes |
| `PROD_SSH_PORT` | The SSH port, if it is not 22 | No |

Or with the GitHub CLI, from the folder holding the files:

```bash
gh secret set PROD_HOST --body "app.example.com"
gh secret set PROD_SSH_USER --body "deploy"
gh secret set PROD_SSH_KEY < hst-deploy
gh secret set PROD_SSH_KNOWN_HOSTS < known_hosts
```

Then delete the private key file from your machine, or store it in a password manager.

No registry token is needed: each deploy signs the VPS in to GitHub Container Registry with the run's own short-lived token, pulls the images, and signs out again.

The first run creates a GitHub environment called `production`. It has no approval rules, so deploys run straight away (TSD §9.3). Its page shows the history of deployments.

---

## 5. First release

Push (or merge) a change to `main`. In the **Actions** tab, the **Release** workflow should show:

1. **Backend build and test** and **Frontend build and test**
2. **Build, scan and push api image** and **… web image**: images appear under the repository's **Packages**
3. **Deploy to Production**: MongoDB starts its replica set and creates the `hst_app` user, then the API and web start, and Caddy gets a certificate
4. **Create GitHub Release**: a release `v1.0.<run number>` with the commit message as its notes

Then open `https://<your domain>`: you are sent to the sign-in page. `https://<your domain>/api/docs` shows Swagger UI.

### 5.1 Create the first organisation and Admin

Organisations are created by the platform operator with the operator key from §2.3 (FSD §10.9). From any machine:

```bash
curl -X POST https://<your domain>/api/v1/operator/organisations \
  -H "Authorization: Bearer <operator key>" \
  -H "Content-Type: application/json" \
  -d '{"organisationName":"Acme Homes","adminName":"Alex Morgan","adminEmail":"alex@acme-homes.co.uk"}'
```

Or in Swagger UI: **Authorize → operator**, paste the key, then run `POST /api/v1/operator/organisations`.

The response contains a **temporary password**, shown only once and valid for 72 hours. Give it to the Admin securely. They sign in at `https://<your domain>` and must choose a new password straight away.

If the call returns `401`, check that `Operator__ApiKeyHash` in `/opt/hst/.env` is the hash of the key you are sending, then run `docker compose up -d api`.

---

## 6. Day-to-day operations

All commands run on the VPS as the deploy user, in `/opt/hst`.

| Task | Command |
|---|---|
| See what is running | `docker compose ps` |
| See which version is deployed | `grep HST_VERSION .env` |
| Read the API log files | `ls logs/api` then `less logs/api/api-<date>.log` |
| Follow the API log | `tail -f logs/api/api-*.log` or `docker compose logs -f api` |
| Find one request | `grep -A5 "<32-character trace ID>" logs/api/*.log`. The ID is the middle part of the `X-Trace-Id` header, or the "Reference" shown to users. |
| Restart the API | `docker compose restart api` |

### Roll back by hand

```bash
cd /opt/hst
grep HST_VERSION .env                                   # current version
sed -i 's/^HST_VERSION=.*/HST_VERSION=1.0.41/' .env     # the version to go back to
docker compose up -d --no-build
```

Versions are listed under **Releases** and **Packages** on GitHub. The deploy step also rolls back by itself if a new version does not become ready within 2 minutes.

### Log request and response bodies (temporarily)

To investigate a problem, payload logging can be switched on without a release (TSD §6.2):

```bash
sed -i 's/^Logging__LogPayloads=.*/Logging__LogPayloads=true/' .env
docker compose up -d api
# … reproduce the problem, read logs/api …
sed -i 's/^Logging__LogPayloads=.*/Logging__LogPayloads=false/' .env
docker compose up -d api
```

Passwords and tokens are masked, but bodies still contain personal data (names, emails), so switch it off again afterwards.

### Settings renamed in later releases

| Old line in `.env` | What to do |
|---|---|
| `ForwardedHeaders__KnownNetwork=172.20.0.0/16` | No longer used and can be deleted. The replacement, `ForwardedHeaders__KnownNetworks`, defaults to the private ranges Docker uses, which is right for this set-up. |

### Change a setting

Edit `/opt/hst/.env`, then run `docker compose up -d`. Compose recreates only the containers whose settings changed.

---

## 7. Troubleshooting

| Symptom | Likely cause |
|---|---|
| Deploy fails with "Missing secrets" | One of the secrets in §4 is not set, or has a typo in its name. |
| Deploy fails at "Set up SSH" or "Copy deployment files" with `Host key verification failed` | `PROD_SSH_KNOWN_HOSTS` does not match the VPS. Run `ssh-keyscan` again (§3). |
| `Permission denied (publickey)` | The public key is not in the deploy user's `authorized_keys`, or `PROD_SSH_KEY` is not the whole private key. |
| `.env is missing` | Create `/opt/hst/.env` (§2.3). |
| `Could not pull the images` | `GHCR_OWNER` in `.env` is wrong or not in lower case. |
| "did not become ready" and a rollback | Read the API log printed in the job, and `logs/api` on the VPS. Most often the API cannot reach MongoDB: check `MONGO_APP_PASSWORD` has not changed since the first deploy. |
| `Port(s) 80 443 on the VPS are used by another program`, or `failed to bind host port 0.0.0.0:80/tcp: address already in use` | A web server installed on the VPS holds the ports. See §2.4. |
| Caddy has no certificate | The domain's A record does not point at the VPS yet, or ports 80/443 are closed. See `docker compose logs proxy`. |
