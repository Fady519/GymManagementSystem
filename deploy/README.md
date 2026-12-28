# Running Power Fitness on one server (Docker)

One server runs everything: SQL Server Express, the API (ASP.NET Core 10), the website (Next.js 16) and Caddy, which gets and renews the HTTPS certificate by itself.

```
internet ──443──> Caddy ──/api /uploads /hubs /health──> api:8080 ──> db:1433
                        └──────────── every other page ──> web:3000
```

Only ports 22, 80 and 443 are open to the internet. The database and the API are not reachable from outside the server.

| File | Purpose |
|---|---|
| `docker-compose.yml` | The four services and their volumes |
| `Caddyfile` | HTTPS certificate and routing |
| `.env.example` | All settings. Copied to `.env` on the server; `.env` is never committed |
| `api.Dockerfile` / `web.Dockerfile` | Builds the API and the website |
| `server-setup.sh` | Prepares a fresh server (once) |
| `deploy.sh` | First install and every update |
| `backup.sh` / `restore.sh` | Encrypted backups and restore |
| `import.sh` | Moves a gym's existing members in from Excel / CSV |
| `sql/` | Creates the database and a dedicated login for the API (the API never uses `sa`) |

---

## 1) First install

**Before you start:**
- An Ubuntu 24.04 server with at least 4 GB of RAM (8 GB is comfortable).
- Your SSH key added to the server.
- The domain pointing at the server: an `A` record with its IP. On Cloudflare, set it to **DNS only** (grey cloud).

```bash
ssh root@SERVER_IP
git clone https://github.com/Fady519/GymManagementSystem.git /opt/gym
cd /opt/gym
git checkout fullstack
sudo bash deploy/server-setup.sh      # once
cd deploy
./deploy.sh                           # the first run creates .env and stops
nano .env                             # SITE_DOMAIN, GYM_NAME, SUPERADMIN_EMAIL (and email settings if ready)
./deploy.sh                           # builds and starts everything
```

**What the second run does:**
- Generates every password and key in `.env` at random: SQL, JWT and the backup passphrase.
- The API creates the database and its tables, then the gym owner's account (SuperAdmin).
- The owner's password is printed **once** on the screen and then removed from `.env`. Keep it in a password manager and hand it over in person; it must be changed at the first sign-in.
- Finally it checks that `https://<domain>/health` answers.

**Keep a copy outside the server** (in a password manager): the whole `.env`, or at least `BACKUP_PASSPHRASE`. Without it, the backups can't be opened.

**Email (Resend or any SMTP service):**
1. Create an API key.
2. Put it in `SMTP_PASSWORD`.
3. Set `SMTP_ENABLED=true` and `SMTP_FROM_EMAIL=no-reply@<domain>`.
4. Run `./deploy.sh` again.

---

## 2) Updates

```bash
cd /opt/gym/deploy && ./deploy.sh
```

**In order, the script:**
1. Runs `git pull`.
2. Takes a backup before changing anything.
3. Builds.
4. Starts the new version.
5. Waits until the API and the website report healthy.

Database migrations are applied by the API when it starts.

**If an update breaks something:** `./deploy.sh --rollback` goes back to the previous version. If the update changed the database, also restore the backup taken just before it (section 3).

**Before an update with a migration on real data:** try it first on a staging copy or on your own PC (section 5).

---

## 3) Backups and restore

- **Every night at 03:30 (gym time)** one encrypted archive is written to `backups/archives`. It holds:
  - the database;
  - photos and payment screenshots;
  - the Data Protection keys;
  - the `.env` file.
- **Local copies** are deleted after 14 days.
- **Off-server copy:** when `RCLONE_REMOTE` is set, each archive is also copied off the server (e.g. Google Drive) and kept there for 90 days.
- **Log:** `/var/log/gym-backup.log`.

**Set up the off-server copy once:**
1. Run `rclone config` and create a remote named `gdrive` (Google Drive or any object storage).
2. In `.env`: `RCLONE_REMOTE=gdrive:PowerFitness-backups`.
3. Run `./backup.sh` by hand once and check that the file arrived.

**Alert when backups stop:** put a healthchecks.io URL in `BACKUP_PING_URL`. If a night's backup doesn't happen, you get an email.

**Restore:**
```bash
ls backups/archives
./restore.sh backups/archives/powerfitness-20270115-033000.tar.gpg
```
- It asks you to type `RESTORE` before it starts.
- It backs up the current state before replacing anything.

**On a brand-new server** (the old one is gone):
1. Run `server-setup.sh`.
2. Download the archive from the remote into `deploy/backups/archives`.
3. Run `./restore.sh <archive>`. It asks for the passphrase and brings back `.env` and everything else.
4. Point the DNS record at the new IP.

**Test a restore every month or two** on your PC or a test server. A backup you have never restored is not a backup yet.

---

## 4) Everyday commands

```bash
cd /opt/gym/deploy
docker compose ps                         # service status
docker compose logs -f --tail 100 api     # API logs
docker compose logs --tail 100 web caddy
docker compose restart api
df -h && docker system df                 # disk space
```

| Problem | What to do |
|---|---|
| No certificate | The domain must point at the server's IP and port 80 must be open; on Cloudflare use DNS only. Then check `docker compose logs caddy`. |
| API not healthy | Check `docker compose logs api`; usually a value in `.env` or a migration. |
| Database won't start | Not enough RAM: lower `SQL_MEMORY_LIMIT_MB` (e.g. 1536 on a 4 GB server). |
| Emails don't arrive | Is `SMTP_ENABLED=true`, the API key right, and the domain verified with the email service? |
| Disk full | `docker image prune -a`, and look at `backups/archives`. |

---

## 5) Trying it on your PC (Windows + Docker Desktop)

```powershell
cd deploy
copy .env.example .env
# in .env:  SITE_DOMAIN=localhost:8443  HTTP_PORT=8880  HTTPS_PORT=8443  SUPERADMIN_EMAIL=you@example.com
docker compose --env-file .env up -d --build
```

- **Passwords:** fill `SQL_SA_PASSWORD`, `DB_APP_PASSWORD`, `JWT_KEY` and `SUPERADMIN_PASSWORD` in `.env` yourself (upper and lower case letters and digits, no symbols; `JWT_KEY` longer than 32 characters), because `deploy.sh` is a bash script. Or run it from WSL.
- **Ports:** 8880 and 8443 instead of 80 and 443, because port 80 is often taken on Windows (IIS, for example).
- **Open** `https://localhost:8443`. The browser warns about the certificate because Caddy issues a local one for testing; that is expected.
- **Stop:** `docker compose down`. To delete the data as well: `docker compose down -v`.

---

## 6) Several gyms on one server

- One folder per gym, each with its own copy of the repository.
- Each folder's `.env` has its own `COMPOSE_PROJECT_NAME` and domain, so every gym gets its own containers, database and volumes.
- Only one Caddy can listen on 80/443, so the second gym means moving Caddy into a shared compose file.

---

## 7) Moving a gym's existing members in (Excel / CSV)

The tool reads the member file, checks every row, then adds each member with their memberships and payments.
Files go in `deploy/import/`, which is never committed (they hold real people's data).

```bash
cd /opt/gym/deploy
./import.sh --template                # import/members-template.xlsx, with this gym's plans
./import.sh members.xlsx              # check only: nothing is saved, the report is import/members-report.csv
./import.sh members.xlsx --commit     # check, type IMPORT, backup, then save
./import.sh members.xlsx --commit --skip-errors   # save the clean rows only; the others stay in the report
```

- **Columns:** only the name and the mobile number are required; email, birth date and gender are optional. For memberships: plan, plan type (e.g. gym / fitness), start, end, amount paid, amount remaining, price and payment method. Column names may be English or Arabic, in any order; any other column is ignored (and listed in the report).
- **Plan type + plan:** with a "type" column (Fitness) and a plan column (Monthly), it looks for a plan named "Fitness Monthly". Create the plans with those names before importing.
- **The mobile number is the key:** several rows with the same number are that member's memberships. A number that already exists is skipped, so running the same file twice is safe.
- **Dates** are day/month/year. **End date** = the last day the member may come in; when empty it is the plan's length.
- **Amount paid** becomes a payment dated on the start day (it counts in that month's revenue). **Amount remaining** stays due on the member: the reception sees it at check-in and collects it in installments. Price = paid + remaining; with neither, the plan's price and no payment.
- **All or nothing:** if anything fails halfway, no member is saved.
- Imported members can check in, renew and get a card right away; their online accounts are linked by the gym (an invite), not by self sign-up with the same email.
- Delete the files in `import/` from the server once the move is done.
