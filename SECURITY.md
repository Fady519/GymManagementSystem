# Security

This document summarises how the Power Fitness gym management system protects its data, what was reviewed,
and how to deploy and run it safely. Report a vulnerability privately to the repository owner
(do not open a public issue with exploit details).

## Architecture and trust boundaries

```mermaid
flowchart LR
    B["Browser"] -->|"HTTPS: pages + /api + /uploads"| N["Next.js (Vercel)<br/>CSP, HSTS, proxy"]
    N -->|"HTTPS, X-Forwarded-For"| A["ASP.NET Core API<br/>JWT, policies, rate limits"]
    A --> D[("SQL Server")]
    A --> F["uploads/ (public images)<br/>private-uploads/ (payment proofs)"]
    G["Payment gateway (Paymob)"] -->|"HMAC-signed webhook"| A
    A -->|"SMTP (optional)"| M["Mail server"]
```

- The browser talks only to the Next.js site; `/api` and `/uploads` are proxied, so the API needs no CORS and
  refuses cross-origin calls by default.
- One exception: the staff notifications hub (`/hubs/notifications`, SignalR) is reached directly on the API host,
  because the Vercel proxy can't carry WebSockets. CORS is enabled for that path only, only for the trusted site
  origins (`Email:FrontendBaseUrl` + `Security:AllowedOrigins`), and the hub requires the Admin/SuperAdmin policy.
- The API trusts nothing from the client except a valid signed access token: roles, member id and trainer id come
  from the token, never from the URL or the body.

## Threat model (summary)

| Threat | Protection |
| --- | --- |
| Password guessing / credential stuffing | Per-IP rate limit (10/min) on login, register, forgot/reset password and accept-invite; account lockout after 5 failures for 15 minutes; same error for "no such email" and "wrong password", with equal timing (a dummy hash is checked for unknown emails). |
| Account enumeration | Forgot-password always returns the same message; reset / invite errors use one generic code. Registering with an existing email returns 409 (needed for the sign-up form) but is rate limited. |
| Stolen sessions | 15-minute access tokens; refresh token in an `HttpOnly; Secure; SameSite=Lax; Path=/api/auth` cookie, stored hashed, rotated on every use, with reuse detection (a replayed token signs out every session). Password change / reset signs out all other sessions. |
| CSRF on the cookie endpoints | `SameSite=Lax` plus an origin check on every `/api/auth/*` endpoint: a request whose `Origin` is not the site (`Email:FrontendBaseUrl` or `Security:AllowedOrigins`), or with `Sec-Fetch-Site: cross-site`, gets 403 `Auth.UntrustedOrigin`. All other endpoints use a bearer token, which browsers never attach automatically. |
| Broken access control / IDOR | Secure-by-default fallback policy (login required) and explicit role policies on every endpoint, checked by an automated test against a committed endpoints table (`GymManagement.Tests/Snapshots/ENDPOINTS.md`). Member endpoints have no id in the URL; per-object endpoints (receipts, payment requests, proofs, bookings, trainer classes) check ownership and answer 404 / 403 for someone else's data. Admins cannot change a SuperAdmin. |
| Temporary passwords | Staff-set passwords follow the password policy (8+ chars, upper, lower, digit) and set `MustChangePassword`. The token then carries a `pwdChange` claim and the API refuses every endpoint except `auth/me`, `change-password`, `logout`, `refresh` and `GET /api/account` (403 `Auth.PasswordChangeRequired`) until the password is changed. |
| Invite / reset links | Data Protection tokens bound to the user's security stamp and purpose: single-use (setting the password changes the stamp), reset links expire after `Email:ResetPasswordLinkMinutes` (60), invites after `Email:InviteLinkDays` (3). Links are never logged. |
| Malicious uploads | Max 2 MB (photos, logo, hero) / 5 MB (payment proofs); the type comes from the file's bytes and structure (JPEG segments, PNG chunks, WEBP chunks), not the name or Content-Type; malformed files are rejected; EXIF (GPS, device), XMP, comments and text chunks are removed and anything after the end of the image is dropped (JPEG orientation kept); random file names; `/uploads` serves only `.jpg/.png/.webp` with `nosniff` and `CSP: default-src 'none'; sandbox` (never HTML/SVG). Payment screenshots live in a separate private folder and are streamed only to staff and their owner, with `Cache-Control: no-store`. |
| XSS | React escaping; no `dangerouslySetInnerHTML` with user data (JSON-LD is escaped against `</script>`; the brand-colour style only accepts `#RRGGBB`); admin-entered links must be https (rendered through `safeHttpUrl`); the map embed must be an https Google Maps embed URL (no credentials, no custom port) and is shown in a sandboxed, `no-referrer`, click-to-load iframe; email templates HTML-encode every value. |
| Live notifications | The hub needs a staff token (members and trainers get 403, anonymous 401). Browsers can't send headers on WebSockets, so the token is accepted from `?access_token=` **only** on `/hubs/*` (everywhere else a query-string token is ignored), and request logging writes the path without the query string. Notifications carry only names, plan, amount and a dashboard link; read state is per staff member. |
| Spreadsheet formula injection | CSV cells starting with `= + - @`, tab or CR (also after leading spaces) get a leading apostrophe; Excel cells are always text and formula-like text gets Excel's quote-prefix style. |
| Payment fraud | Prices are always computed on the server from the plan; the client never sends an amount. Approvals create the membership + payment in one transaction, guarded by a row version (no double approval). Gateway webhooks are verified with HMAC before anything is read, matched by our random reference, idempotent (unique transaction id) and the paid amount and currency must equal the requested amount, otherwise the request is marked failed and nothing is created. |
| Information leakage | Generic 500 ProblemDetails (exceptions only in the logs), Swagger off in Production by default, no `Server` header, `no-store` on API responses, `no-referrer` from the API. |
| Weak configuration | In Production the API refuses to start with a missing, short, repetitive or sample `Jwt:Key`, or with the Fake payment gateway (unless explicitly allowed for a public demo). |
| Vulnerable dependencies | `dotnet list package --vulnerable --include-transitive` and `npm audit --omit=dev` were clean at the last review (December 2026); the test script checks the .NET packages on every run. |
| Staff seeing the money | Revenue, payments lists, expenses totals, profit, reports and their exports need the `FinanceAccess` policy (gym owner only), set per action and covered by the endpoint-security test. Staff see only the expenses they recorded themselves, and can change one only on the day they entered it; the dashboard summary strips every money figure for them on the server. |
| Part payments | Amounts are checked on the server: the part paid can't exceed the price, an installment can't exceed what is still due, a refund can't exceed what was actually paid, and a cancelled membership owes nothing. A database check keeps `0 <= AmountDue <= Price`. |
| Public demo abuse | With `DemoMode:Enabled`, a middleware right after authentication answers 403 `Demo.ReadOnly` to every POST / PUT / PATCH / DELETE from a demo account (and every anonymous one except sign-in / sign-out), so the demo can't be changed or used to send emails, whatever client calls the API. The demo records no client IPs in its audit log. |
| Staff abuse / repudiation | Sensitive staff actions are written to an append-only audit log in the same transaction as the action, readable only by the SuperAdmin (see below). |

## Audit log

Sensitive staff actions are recorded in the `AuditLogs` table and shown on `/dashboard/audit-log`
(`GET /api/audit-logs`, `GET /api/audit-logs/actions`, `GET /api/audit-logs/export`).

**What is recorded:** refunds and cancellations of memberships, freezes / unfreezes, plan price changes, plan
create / edit / activate / deactivate / delete, every gym-settings section (gym details and website texts, opening
hours, business rules, payment methods, logo / hero image), admin accounts created, accounts disabled / enabled,
temporary passwords set (for admins, trainers and members), payment requests approved / rejected by staff, members and
trainers deleted, and classes cancelled. Each row has the time (UTC, shown in the gym's time zone), the actor's
account id plus a snapshot of their name and email, the client IP (the real client IP when
`ReverseProxy:TrustForwardedHeaders` is on), the action, the record (type + id), a short summary and the
**old → new values of only the fields that changed**.

**Integrity:** the row is added to the same unit of work as the action and saved by the same `SaveChanges` (one
database transaction), so an action can't be saved without its audit row and a refused or failed action writes none.
(Two flows write the row right after the action because the record's id only exists after the insert: plan created,
admin account created — the latter still inside the account's transaction.) The API has no endpoint that edits or
deletes audit rows, and there is no foreign key to the account, so deleting or renaming a user never changes the log.

**Secrets are never stored:** passwords (only "a temporary password was set" is logged), password hashes, security
stamps, tokens, invite / reset links, API keys and HMAC secrets are masked as `***` by field name (in the diff
helper and again when the row is written), whatever a caller passes. Values are capped at 1,000 characters.

**Who can see it: SuperAdmin only** (`SuperAdminOnly` policy; Admins, Trainers and Members get 403, the website hides
the page and redirects Admins like `/dashboard/users`). Reason: the audit log is the owner's oversight of what staff
did, *including other admins*; least privilege says the people being monitored should neither browse each other's
actions nor learn the details of how they are monitored. The Excel / CSV export uses the same formula-injection
protection as the other exports.

**Retention:** rows are kept indefinitely (they are small: a few hundred bytes each, indexed on time, actor, action
and record). If a retention period is needed (e.g. for privacy rules), delete old rows with a scheduled SQL job, e.g.
`DELETE FROM AuditLogs WHERE CreatedAt < DATEADD(year, -3, SYSUTCDATETIME())`, and keep a backup of what was removed.

## Security headers

**API** (every response): `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`,
`Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` (plus `sandbox` on `/uploads`),
`Cross-Origin-Opener-Policy: same-origin`, `Permissions-Policy` (no camera/mic/geolocation/payment), `Cache-Control: no-store`
on `/api`, HSTS outside Development.

**Website** (`gym-web/next.config.ts`):

```
default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:;
font-src 'self' data:; connect-src 'self'; frame-src https://www.google.com https://google.com https://maps.google.com;
media-src 'self' blob:; worker-src 'self' blob:; manifest-src 'self'; object-src 'none'; base-uri 'self';
form-action 'self'; frame-ancestors 'none'; upgrade-insecure-requests
```

plus HSTS (2 years, production), `X-Frame-Options: DENY`, `nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`
and `Permissions-Policy: camera=(self), microphone=(), geolocation=(), payment=(), usb=()` (the camera is needed by the
QR check-in scanner).

Known trade-offs:
- `script-src 'unsafe-inline'`: Next.js streams its bootstrap and RSC payload as inline scripts. A per-request nonce would
  make every page dynamic and disable the cached static shells (Cache Components / PPR). XSS is handled at the source
  instead (see above); the CSP still blocks scripts from other origins, plugins, framing, `<base>` hijacking and form posts
  to other sites. `'unsafe-eval'` is added in development only.
- `style-src 'unsafe-inline'`: needed for the brand-colour `<style>` tag and inline styles from Radix / framer-motion.
- Adding an external resource later (analytics, a CDN, an external API) requires updating the CSP.

## Deploying safely

### Required secrets (environment variables, never in the repository)

| Variable | Notes |
| --- | --- |
| `ConnectionStrings__DefaultConnection` | SQL Server connection string. Use a SQL login with only the rights the app needs (db_datareader, db_datawriter; db_ddladmin only if `Database__MigrateOnStartup=true`). |
| `Jwt__Key` | At least 32 random characters, e.g. `[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))`. The API refuses to start in Production with a weak key. |
| `SuperAdmin__Email` / `SuperAdmin__Password` | First SuperAdmin; change the password after the first login. |
| `Smtp__*` | Optional (see `appsettings.Production.json`); a Gmail App password, never the account password. |
| `Payments__Paymob__*` | Only when online payment is enabled (see below). |

### Recommended settings

- `DataProtection__KeysPath` = a folder **outside** the web root (e.g. `D:\home\gym-keys`): keeps invite / reset links
  valid across restarts. Back it up; deleting it invalidates pending links (nothing else).
- `FileStorage__RootPath` (public images) and `FileStorage__PrivateRootPath` (payment proofs, default `private-uploads`):
  keep the private folder outside the web root; back both up.
- `ReverseProxy__TrustForwardedHeaders=true` only when the API is reachable through the Next.js proxy (so the rate limit sees
  the real client IP); otherwise leave it false.
- `Email__FrontendBaseUrl` = the public site URL (used in emails and as the trusted origin for the login cookie);
  `Security__AllowedOrigins` for any extra site origins.
- Keep `Swagger__Enabled` unset (off) in Production.
- Production uses `Database__MigrateOnStartup=false`: apply `_deploy/migrations-idempotent.sql` (generated with
  `dotnet ef migrations script --idempotent`) with `sqlcmd -I` before deploying a new version. The script can run twice.

### Rotating keys

- **JWT key**: set a new `Jwt__Key` and restart. Existing access tokens stop working at once; users are signed in again
  through their refresh cookie (refresh tokens are random values in the database, not signed with the key).
- **Sign everyone out**: delete the rows of `RefreshTokens` (or revoke them: `UPDATE RefreshTokens SET RevokedAt = SYSUTCDATETIME() WHERE RevokedAt IS NULL`).
- **Data Protection keys**: delete the key folder and restart; only pending invite / reset links are affected.
- **Paymob HMAC / secret keys**: regenerate in the Paymob dashboard, update the variables, restart.
- **SMTP / database passwords**: change at the provider, update the variable, restart.

### Backups

- Daily SQL Server backups (full + log if possible), kept off the server, restore tested regularly.
- Back up `uploads/`, `private-uploads/` and the Data Protection key folder with the database.
- Logs (`logs/`, 14 days) contain emails and request paths but never passwords, tokens or invite links; protect them like
  personal data.

## Online payments (Paymob)

Online payment is **off** by default (`Payments__Gateway__Provider=None`). `Fake` is a sandbox for local development and
demos: it shows a test page with "Pay" / "Fail" buttons and processes the result through the same signed-webhook code path;
Production refuses it unless `Payments__Gateway__AllowFakeInProduction=true` (public demo only: anyone could "pay" without
money).

To enable Paymob (cards and mobile wallets):

1. In the Paymob dashboard create the payment integrations (card, wallet) and note their integration ids, the secret key,
   the public key and the HMAC secret.
2. Set:
   ```
   Payments__Gateway__Provider=Paymob
   Payments__Paymob__SecretKey=<secret key>
   Payments__Paymob__PublicKey=<public key>
   Payments__Paymob__HmacSecret=<HMAC secret>
   Payments__Paymob__IntegrationIds__0=<card integration id>
   Payments__Paymob__IntegrationIds__1=<wallet integration id>
   Payments__Paymob__NotificationUrl=https://<site>/api/payments/gateway/webhook
   Payments__Paymob__RedirectionUrl=https://<site>/me/payment-requests
   ```
3. In the Paymob dashboard set the transaction processed callback to the same `NotificationUrl`.
4. Test with Paymob's test integration and test cards first. The implementation follows the Paymob Intention API and the
   documented HMAC-SHA512 callback fields; it is a skeleton that has not been run against live keys, so verify the
   callback field names and HMAC with a real test transaction before going live.

The member is redirected back to the site, but the membership is created **only** by the verified webhook; the redirect's
query string is never trusted.

## Security review log (December 2026)

| Severity | Finding | Fix |
| --- | --- | --- |
| High | `MustChangePassword` was enforced only in the web app; the API accepted every call with a temporary password. | `pwdChange` claim + `PasswordChangeRequiredMiddleware`. |
| High | Vulnerable transitive packages (Microsoft.Extensions.Identity.Core, Microsoft.Bcl.Cryptography, System.Security.Cryptography.Pkcs) and npm (cross-spawn critical, undici / zod / body-parser / follow-redirects high...). | Patched to 10.0.16 / pinned Bcl.Cryptography; `npm audit fix` (0 left). |
| Medium | Uploads were checked by magic bytes only: polyglot files (image header + HTML/ZIP) were accepted and EXIF GPS data was published; `/uploads` served any file type. | Structural validation + metadata stripping; `/uploads` limited to images with `sandbox` CSP. |
| Medium | Website had no Content-Security-Policy / HSTS / Permissions-Policy. | Headers in `next.config.ts`. |
| Medium | Production could start with a sample JWT key. | `ProductionSafetyChecks`. |
| Low | Cookie endpoints relied on SameSite only. | Origin / Sec-Fetch-Site check. |
| Low | Login response time revealed whether an email exists. | Dummy hash for unknown emails. |
| Low | JSON-LD built from admin text was not escaped against `</script>`; admin social links were rendered without a scheme check; map iframe not sandboxed. | Escaped JSON, `safeHttpUrl`, sandboxed `no-referrer` iframe, stricter embed validation. |
| Low | Formula-like Excel cells could become formulas after editing; CSV injection after leading spaces. | Quote prefix + trimmed check. |
| Low | Data Protection keys were not persisted on hosts without a user profile (invite links broke on restart). | `DataProtection:KeysPath`. |
| Info | Registration reveals that an email is registered (409). | Accepted for usability; rate limited. |
| Info | Lockout reveals that an account exists after 5 failures. | Accepted (standard Identity behaviour); rate limited per IP. |

## Final pass (Phase 7, December 2026)

| Severity | Finding | Fix |
| --- | --- | --- |
| Medium | Reports and Excel / CSV exports had no rate limit: one admin account (or a stolen token) could keep the database busy with large exports. | Per-user `expensive` limiter (`RateLimiting:ExpensivePermitLimit`, 20 / minute) on `/api/reports`, `/api/exports/*` and `/api/audit-logs/export`; 429 when exceeded (tested). |
| Medium | Sensitive staff actions left no trace (refunds, cancellations, price and settings changes, account disable/enable, approvals, temporary passwords). | Audit log (see above), SuperAdmin only. |
| Low | Response compression over HTTPS could make token responses measurable (BREACH-style). | Compression is never applied to `/api/auth/*`, the SignalR hub or uploads (tested). |
| Low | A server-side response cache could leak signed-in data. | The output cache only stores anonymous `GET` responses of the public landing-page endpoints (requests with a token are never cached or served from it; tested) and every change evicts it. |
| Info | Dependency audit: `dotnet list package --vulnerable --include-transitive` = none; `npm audit --omit=dev` = 1 moderate (`semver`, a build-time transitive dependency, no high / critical). | Nothing to fix at high / critical level. |
| Info | Secrets in the branch history: the new commits were scanned for keys, passwords and private keys; only test fixtures and the local QA SuperAdmin used by the e2e specs were found (never valid in production). | None. |
