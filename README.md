<div align="center">

<img src="https://capsule-render.vercel.app/api?type=waving&color=0:4F46E5,50:4338CA,100:1E1B4B&height=220&section=header&text=Power%20Fitness&fontSize=58&fontColor=ffffff&fontAlignY=36&desc=Full%20Stack%20Gym%20Management%20System%20%E2%80%94%20ASP.NET%20Core%2010%20%2B%20Next.js%2016&descSize=17&descAlignY=58&descColor=ffffff" width="100%"/>

[![Live Demo](https://img.shields.io/badge/Live%20Demo-power--fitness--gym.vercel.app-4F46E5?style=for-the-badge&logo=vercel&logoColor=white)](https://power-fitness-gym.vercel.app)
[![LinkedIn](https://img.shields.io/badge/LinkedIn-Fady%20Kaiser-0A66C2?style=for-the-badge&logo=linkedin&logoColor=white)](https://www.linkedin.com/in/fady-kaiser/)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?style=flat-square&logo=csharp&logoColor=white)
![EF Core](https://img.shields.io/badge/EF%20Core-10-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL%20Server-CC2927?style=flat-square&logo=microsoftsqlserver&logoColor=white)
![Next.js 16](https://img.shields.io/badge/Next.js-16-000000?style=flat-square&logo=nextdotjs&logoColor=white)
![React 19](https://img.shields.io/badge/React-19-61DAFB?style=flat-square&logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-3178C6?style=flat-square&logo=typescript&logoColor=white)
![Tailwind CSS](https://img.shields.io/badge/Tailwind%20CSS-4-06B6D4?style=flat-square&logo=tailwindcss&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?style=flat-square&logo=docker&logoColor=white)
![Tests](https://img.shields.io/badge/tests-702%20passing-16A34A?style=flat-square&logo=xunit&logoColor=white)

**Everything a gym needs, end to end:** a public website, an admin dashboard for the front desk,<br/>
a portal for trainers and a portal for members — in English and Arabic (RTL), light and dark.

Built the **full cycle** on my own: planned, built phase by phase, tested, secured, load-tested, containerized and deployed.<br/>
Ready for a real gym to run its daily work on, with **security, performance and scalability** designed in from the start.

</div>

---

## 🚀 Try it in 10 seconds

Open the **[live demo](https://power-fitness-gym.vercel.app/login)** and sign in with one of the demo accounts:

| Role | Email | Password | What you will see |
|---|---|---|---|
| **Gym owner** | `owner@demo.gym` | `Demo@Gym2026` | Everything, including the money: revenue, expenses, profit, amounts still owed, reports, audit log, settings |
| **Reception staff** | `admin@demo.gym` | `Demo@Gym2026` | Members, memberships, collecting payments, classes, check-in desk (no revenue or profit figures) |
| **Trainer** | `trainer@demo.gym` | `Demo@Gym2026` | Today's classes, rosters, attendance, class history |
| **Member** | `member@demo.gym` | `Demo@Gym2026` | Membership card, QR check-in code, class booking, payments |

Sign in as the owner, then as the staff member, and compare: the same dashboard hides every money figure from the staff, and the API refuses those endpoints too.

The demo is **read-only**: every page and button works, but the API refuses any change made with a demo account (enforced on the server, not just hidden in the UI). It holds ~3 months of made-up activity (40 members, 6 trainers, 240 classes, 1,400+ bookings, 1,000+ check-ins, a quarter of expenses), and a daily job moves its dates forward, so "today" in the demo is always today.

> [!NOTE]
> The API runs on a free hosting plan, so the very first request after a quiet period can take a few seconds while the server wakes up.

---

## 🆕 What a gym needs to switch to it

The latest round of work focused on what a real gym asks for before it moves off its old system:

- **Owner-only finances:** revenue, expenses (maintenance and monthly bills such as rent, electricity, water and internet), profit, reports and exports are visible to the gym owner only. Staff record their own expenses and see only those. Enforced per endpoint by authorization policies, not just hidden in the UI.
- **Part payments and installments:** a membership can be sold with part of the price paid. The rest stays on the member and is collected in installments, each with a receipt that shows what is still due. The reception sees "still owes X" when the member scans in, there is an "owes money" filter, and the owner sees the total outstanding.
- **Members with just a name and a phone number:** email, birth date and gender are optional, because many gyms never collected them. An online account still needs an email, and the API says so. Each member's page has a one-click WhatsApp link.
- **Data migration from Excel / CSV:** a command-line import for moving a gym's existing members (tested with 5,000) into the system. It reads Arabic or English column names in any order, Egyptian phone formats, Arabic digits and day-first dates. It always does a dry run first and writes a row-by-row report of problems. The import itself is all-or-nothing in one transaction, safe to re-run, and needs only a name and a phone number per member.
- **Docker deployment kit for a VPS:** Docker Compose (API, website, SQL Server, Caddy with automatic HTTPS), scripts for first install, updates with rollback, encrypted nightly backups with an off-server copy, restore, and several gyms on one server, each isolated. See [deploy/README.md](deploy/README.md).
- **A read-only public demo:** a server-side switch that lets the demo accounts open everything but change nothing, keeps visitors from signing up, hides client IPs from the audit log, and moves the demo's dates forward every day so it never goes stale.

---

## 🔁 Built the full cycle

| Stage | What was done |
|---|---|
| **Plan** | Domain, roles and business rules first, then delivery in phases: 9 backend + 8 frontend phases, each on its own `phase/*` branch and tag |
| **Build** | REST API in three layers + Next.js app, bilingual (EN / AR, RTL); every business rule is enforced by the API, not only the UI |
| **Test** | 702 xUnit test cases (integration tests against a real SQL Server) + 11 Playwright end-to-end specs; an OpenAPI contract snapshot catches breaking changes |
| **Secure** | Threat model, two recorded security reviews with their fixes, audit log of sensitive staff actions — see [SECURITY.md](SECURITY.md) |
| **Measure** | Reproducible k6 load test with 5,000 members: **150 → 1,705 requests/s, p95 735 → 57 ms, 0 errors** |
| **Ship** | Live on Vercel (web) + MonsterASP / IIS (API + SQL Server); a Docker Compose kit for a gym's own VPS (HTTPS, backups, restore); Production refuses to start with weak secrets |
| **Scale** | Ready to run several API instances behind a load balancer, switched on by configuration — see [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) |

---

## 📸 Screenshots

<table>
  <tr>
    <td width="50%"><img src=".github/screenshots/owner-dashboard.png" alt="Owner dashboard"/><p align="center"><b>Owner dashboard</b> — revenue, expenses and profit, and who still owes money</p></td>
    <td width="50%"><img src=".github/screenshots/owner-expenses.png" alt="Expenses"/><p align="center"><b>Expenses</b> — rent, salaries and bills by category, subtracted from the revenue</p></td>
  </tr>
  <tr>
    <td><img src=".github/screenshots/memberships-amount-due.png" alt="Memberships that still owe money"/><p align="center"><b>Part payments</b> — what each member paid and what is still due</p></td>
    <td><img src=".github/screenshots/owner-dashboard-arabic.png" alt="Owner dashboard in Arabic"/><p align="center"><b>Owner dashboard in Arabic</b> — the money pages are for the owner only</p></td>
  </tr>
  <tr>
    <td width="50%"><img src=".github/screenshots/home-dark.png" alt="Landing page (dark)"/><p align="center"><b>Landing page</b> — texts, hours and brand colour from the gym settings</p></td>
    <td width="50%"><img src=".github/screenshots/admin-dashboard.png" alt="Admin dashboard"/><p align="center"><b>Staff dashboard</b> — members, classes, check-ins and renewals (no money)</p></td>
  </tr>
  <tr>
    <td><img src=".github/screenshots/admin-dashboard-arabic.png" alt="Arabic RTL dashboard"/><p align="center"><b>Full Arabic / RTL support</b> — UI translated, data kept as typed</p></td>
    <td><img src=".github/screenshots/admin-members.png" alt="Members list"/><p align="center"><b>Members</b> — server-side search, filters, paging and Excel export</p></td>
  </tr>
  <tr>
    <td><img src=".github/screenshots/member-portal.png" alt="Member portal"/><p align="center"><b>Member portal</b> — membership card, next class, history</p></td>
    <td><img src=".github/screenshots/trainer-portal.png" alt="Trainer portal"/><p align="center"><b>Trainer portal</b> — today's classes, bookings, attendance rate</p></td>
  </tr>
  <tr>
    <td><img src=".github/screenshots/admin-sessions.png" alt="Class schedule"/><p align="center"><b>Classes</b> — capacity, trainer clash and program rules</p></td>
    <td><img src=".github/screenshots/admin-check-in.png" alt="Check-in desk"/><p align="center"><b>Check-in desk</b> — scan the member's QR code with the camera</p></td>
  </tr>
  <tr>
    <td><img src=".github/screenshots/admin-member-detail.png" alt="Member profile"/><p align="center"><b>Member profile</b> — online account: invite link (copy / WhatsApp) or temporary password</p></td>
    <td><img src=".github/screenshots/admin-settings-arabic.png" alt="Gym settings in Arabic"/><p align="center"><b>Gym settings</b> — details, website texts, opening hours and business rules</p></td>
  </tr>
  <tr>
    <td><img src=".github/screenshots/owner-reports.png" alt="Reports"/><p align="center"><b>Reports</b> — revenue, expenses, profit, memberships and attendance for any period, Excel export</p></td>
    <td><img src=".github/screenshots/admin-settings-branding.png" alt="Branding settings"/><p align="center"><b>Branding</b> — logo, hero image, brand colour and map from the settings</p></td>
  </tr>
  <tr>
    <td><img src=".github/screenshots/membership-card.png" alt="Printable membership card"/><p align="center"><b>Membership card</b> — printable at bank-card size, with the check-in QR code</p></td>
    <td><img src=".github/screenshots/payment-receipt.png" alt="Payment receipt"/><p align="center"><b>Receipts</b> — printable receipt for every payment and refund</p></td>
  </tr>
  <tr>
    <td><img src=".github/screenshots/admin-settings-hours.png" alt="Opening hours settings"/><p align="center"><b>Opening hours</b> — per day, plus dated special hours (e.g. Ramadan)</p></td>
    <td><img src=".github/screenshots/admin-reports-arabic.png" alt="Reports in Arabic"/><p align="center"><b>Reports in Arabic</b> — every page is bilingual and right-to-left</p></td>
  </tr>
  <tr>
    <td><img src=".github/screenshots/member-pay.png" alt="Member pays for a plan"/><p align="center"><b>Pay for a plan</b> — InstaPay, mobile wallet or bank transfer with the gym's details, or card online</p></td>
    <td><img src=".github/screenshots/admin-payment-requests.png" alt="Payment requests inbox"/><p align="center"><b>Payment requests</b> — check the reference and screenshot, then approve or reject</p></td>
  </tr>
</table>

<p align="center">
  <img src=".github/screenshots/mobile-home.png" alt="Mobile landing page" width="230"/>
  &nbsp;&nbsp;
  <img src=".github/screenshots/mobile-member-qr.png" alt="Mobile QR code" width="230"/>
  &nbsp;&nbsp;
  <img src=".github/screenshots/home-light.png" alt="Light theme" width="420"/>
</p>

---

## ✨ Features

<details open>
<summary><b>🌐 Public website (no login)</b></summary>

- Landing page rendered on the server and cached with Next.js 16 **Cache Components** (`"use cache"`): instant load, refreshed in the background about once a minute.
- Live numbers (active members, coaches, classes this week, "from EGP X / month"), plans, programs, weekly schedule, coaches and contact details — all from the database.
- "Open now · until 22:00" badge computed from the per-day opening hours and dated special hours (e.g. Ramadan) in the gym's time zone (Africa/Cairo).
- Gym name, tagline, hero texts, About text (English / Arabic), logo, hero image and an optional brand colour are edited in the dashboard; plan cards show each plan's own features; coach cards show photos and short bios.
- Plans, programs and classes have English and Arabic names/descriptions; each page shows the visitor's language (falling back to the other one).
- Optional Google Maps embed in the contact section, loaded only when the visitor clicks it (no Google request before that).
- Self sign-up for new members; SEO metadata, sitemap and Open Graph previews.
- Each plan card has a "Pay online" button that takes the member to the self-service payment page.
</details>

<details>
<summary><b>🛠️ Admin (front desk & management)</b></summary>

- **Dashboard:** KPIs and charts (revenue vs refunds, member growth, plan mix, check-ins), with period comparison.
- **Members:** multi-step create wizard (online account + invite in the same step), profile photo upload, health record. Works without a mail server: when the invite email can't be sent the admin gets the one-time link (copy / WhatsApp), or sets a temporary password that must be changed at first login.
- **Memberships:** sell (paid in full or in part, the rest collected in installments), renew after it ends, freeze / unfreeze (limits per membership), cancel with partial refund. Pick the start date (today up to N days ahead, set in the settings; 30 by default); a membership that hasn't started yet shows as *Upcoming · starts on …* everywhere. One membership at a time: nothing new can be sold or paid for while a membership is active, frozen or upcoming.
- **Finances (owner only):** expenses by category, profit for any period, amounts still owed by members; staff record expenses but never see the totals.
- **Payments:** every purchase, renewal, installment and refund with method (cash, card POS, InstaPay, mobile wallet, bank transfer, online), an optional transfer / transaction number and the staff member who received it; a printable receipt for each one (save it as PDF from the print dialog).
- **Payment requests inbox:** members' self-service transfers with the reference and screenshot; approve (membership + payment created in one step, member emailed) or reject with a reason. The InstaPay address, wallet numbers and bank details members see are edited in the settings. Online card payments go through a gateway abstraction (Paymob-ready, off by default; a Fake sandbox for demos).
- **Live staff notifications:** a bell with an unread badge, toasts (optional sound) and live-refreshing lists for new sign-ups, payment requests, online payments (paid / failed), cancelled requests, member bookings and memberships ending today, over SignalR (WebSockets with automatic fallback). Notifications are stored, so staff see what they missed; each admin has their own read state.
- **Audit log (owner only):** every sensitive staff action — refunds, cancellations, freezes, plan price changes, settings changes, accounts disabled / enabled, temporary passwords, payment approvals / rejections, deletes — with who, when, from which IP and the old → new values (secrets masked), saved in the same transaction as the action. Filter by period, action, staff member or record, open the details, export to Excel / CSV. Only the Super admin can see it.
- **Membership cards:** printable bank-card-size card with photo, member number, plan, end date and the check-in QR code.
- **Reports:** pick a period and see revenue (income − refunds) by day, plan and method, new members, memberships sold / renewed / frozen / cancelled, check-ins, class attendance rate and a per-trainer table; print it or export it to Excel. Everything is computed by the API.
- **Visits:** each member's check-in history with "visits this month" and a weekly streak.
- **Emails** (when SMTP is configured, e.g. Gmail): invites, welcome, booking confirmation, class cancellation and a daily membership-expiry reminder (N days before, set in the settings; sent once per membership). Each email goes out in the user's own language (English, or Arabic right-to-left), and a failed email never fails the request.
- **Classes:** schedule with capacity, trainer clash detection and trainer-speciality checks; cancelling a class notifies booked members by email.
- **Check-in desk:** scan a member's QR code with the camera (or type / USB-scan the code); one allowed check-in per day, a membership that hasn't started yet is refused until its start date, refused scans logged with the reason.
- **Trainers** (photo, bilingual bio), **plans** (per-plan features), **programs**, **gym settings** (name, contact, logo, hero image, map, website texts, brand colour, expiry-reminder days, per-day + special opening hours, and the business rules: session capacity/length, cancellation deadline, freeze limits, how far ahead a membership may start) and **Excel exports**.
- **My account** for every role: name, photo and password (trainers also edit their public bio).
</details>

<details>
<summary><b>🏋️ Trainer portal</b></summary>

- Today's classes and the next 7 days with live bookings.
- Class roster and attendance marking; class history and attendance rate.
</details>

<details>
<summary><b>🙋 Member portal</b></summary>

- Membership card with days left; personal QR check-in code and a printable membership card.
- Book / cancel classes (capacity, overlapping bookings and the cancellation deadline from the gym settings are enforced by the API).
- Visit history with visits this month and the current weekly streak.
- **Pay for a plan** without coming to the gym: transfer by InstaPay, mobile wallet (Vodafone Cash, Etisalat Cash...) or bank transfer using the gym's details, then send the transfer number and a screenshot; or pay by card online when a gateway is configured. The member picks when the membership starts (if the request is approved after that date, it starts on the approval day). Track each request (pending, approved, rejected).
- Bookings, payment history with printable receipts, and profile.
</details>

<details>
<summary><b>🔑 SuperAdmin</b></summary>

- Creates admin accounts (invite email or temporary password) and enables / disables any account except another SuperAdmin.
</details>

---

## 🏗️ Architecture

```mermaid
flowchart LR
    B["Browser"] -->|"pages + /api/*"| N["Next.js 16 on Vercel<br/>SSR, cached landing page,<br/>rewrites /api and /uploads"]
    N -->|"proxy (same origin for the browser)"| A["ASP.NET Core 10 Web API<br/>IIS on MonsterASP"]
    A --> BLL["Business layer<br/>services, rules, validation"]
    BLL --> DAL["Data layer<br/>EF Core, Unit of Work"]
    DAL --> DB[("SQL Server")]
    A -.->|"invites, resets, cancellations"| M["SMTP"]
```

**Why a proxy?** The browser only ever talks to the Next.js origin. That keeps the refresh-token cookie first-party, removes the need for CORS, and lets the landing page fetch data on the server. The one exception is the live-notifications hub (SignalR), which staff browsers reach directly on the API host; the Content-Security-Policy allows only that origin.

Running more than one API instance (Redis backplane, shared keys, background-job lock) is described in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

| Project | Responsibility |
|---|---|
| `GymManagementAPI` | Controllers, JWT auth & policies, rate limiting, ProblemDetails, security headers, Swagger, Serilog, health checks |
| `GymManagementBLL` | Services and business rules, DTOs, FluentValidation validators, `Result<T>` error model |
| `GymManagementDAL` | EF Core 10 entities & migrations, ASP.NET Core Identity, generic repository + Unit of Work |
| `GymManagement.Tests` | 702 xUnit test cases, mostly integration tests against a real SQL Server (`WebApplicationFactory`) |
| `gym-web` | Next.js 16 App Router frontend (TypeScript, Tailwind CSS 4, shadcn/ui) |

---

## 🧠 Engineering highlights

**Security**
- Short-lived JWT access token (15 min) kept **in memory**; **rotating refresh token** in an `HttpOnly; Secure; SameSite=Lax` cookie, stored **hashed** in the database, with **reuse detection** (a replayed token signs out every session).
- Role-based policies (SuperAdmin / Admin / Trainer / Member) on every non-public endpoint, guarded by an automated endpoint-security test.
- Login rate limiting per client IP (proxy-aware), account lockout after 5 failures, security headers, no server banner.
- Invite and reset links are single-use. Without email, staff can share the invite link or set a temporary password, which the user must replace at the first login (enforced by the API, not only the web app).
- Uploads are checked by their real structure, stripped of EXIF/GPS metadata and served only as images; payment screenshots are private files.
- Content-Security-Policy, HSTS and Permissions-Policy on the website; origin check on the cookie endpoints; formula-injection-safe exports; Production refuses weak secrets. See [SECURITY.md](SECURITY.md).
- Expensive reads (reports, Excel / CSV exports) have a per-user rate limit (20 / minute); response compression is never applied to `/api/auth/*` (BREACH-style leaks).
- Swagger is off in Production unless `Swagger__Enabled=true`.

**Performance** — measured, not guessed ([`tools/perf`](tools/perf/README.md))
- Reproducible k6 load test with Production settings on a data set of 5,000 members, 18,000 memberships + payments, 50,000 check-ins and 10,000 bookings (visitors, staff and logins at the same time, one dev machine):

  | | Before | After |
  |---|---:|---:|
  | Requests / s | 150 | **1,705** |
  | p95 latency | 735 ms | **57 ms** |
  | Dashboard summary p95 | 2,758 ms | **25 ms** |
  | Error rate | 0 % | **0 %** |

- Output cache for the public landing-page endpoints (60 s, evicted on every change), Brotli / gzip, covering indexes that match the hot queries, pooled `DbContext` with retry on transient SQL errors, reports grouped in SQL, and a short single-flight cache for the dashboard summary.
- Uploaded images are served with a 30-day immutable cache; on the frontend, heavy forms, dialogs and the check-in result overlay load after the page (up to ~58 KB less first-load JS per page).

**Scalability** — one instance today, several by configuration ([ARCHITECTURE.md](docs/ARCHITECTURE.md))
- Stateless JWT auth and refresh tokens stored in SQL Server, so any instance serves any request; the Data Protection key ring (invite / reset links) can be shared through SQL Server or Redis.
- Optional Redis: SignalR backplane for live notifications, a shared output cache and settings-changed pub/sub across instances.
- The daily reminder job takes a SQL application lock, so it never runs twice; every list is paged on the server (max 100 per page).

**Data integrity**
- Multi-table writes in one transaction (e.g. sign-up = account + member profile; sale = membership + payment).
- Plan name and price are **copied onto the membership**, so later price changes never rewrite history.
- Optimistic concurrency (`RowVersion`) on classes, soft delete with global query filters, all times stored in UTC and shown in the gym's time zone.
- 60+ machine-readable error codes (`Session.TrainerBusy`, `Booking.CancellationDeadlinePassed`, …) returned as RFC 9457 Problem Details and translated by the frontend.

**Frontend**
- TanStack Query for server state, Redux Toolkit for auth/UI state, React Hook Form + Zod mirroring the API validators.
- API types **generated from the OpenAPI document** (`openapi-typescript`); a snapshot test fails the test run if the contract changes unexpectedly.
- **Internationalization done properly:** every UI string comes from `en` / `ar` message files, enums are stored in English and translated in the UI, user-entered data is stored once as typed (no machine translation), full RTL layout, language detected from the browser and remembered.
- Accessible components (keyboard, focus, ARIA), status colours that pass WCAG AA contrast in both themes, dark mode, responsive down to small phones (admin tables turn into cards).
- Lighthouse (desktop, live site): **100 Accessibility · 100 Best Practices · 100 SEO**.

**Quality**
- 702 backend test cases (auth flows, every business rule, permissions, owner-only finances, installments, the member import, the read-only demo, audit log, scale-out wiring, contract snapshots) + 11 Playwright end-to-end specs (role access, multi-tab sessions, payments, live notifications, audit log, membership start dates).
- 0 build warnings, Conventional Commits, one branch per phase.

---

## 🧰 Tech stack

| Backend | Frontend | Tooling & hosting |
|---|---|---|
| ASP.NET Core 10 Web API | Next.js 16 (App Router, Cache Components) | xUnit + `WebApplicationFactory` |
| Entity Framework Core 10 | React 19 + TypeScript | Playwright |
| SQL Server | Tailwind CSS 4 + shadcn/ui | Swagger / OpenAPI, Postman collection |
| ASP.NET Core Identity + JWT | TanStack Query · Redux Toolkit | ESLint · Prettier |
| FluentValidation | React Hook Form + Zod | Vercel (frontend) |
| Serilog · Health checks | next-intl (EN / AR, RTL) · next-themes | MonsterASP / IIS (API + DB) |
| MailKit (SMTP) · ClosedXML (Excel) | Recharts · html5-qrcode · qrcode.react | Git (Conventional Commits) |
| SignalR · Output cache · Redis (optional) | `@microsoft/signalr` | k6 load tests |
| | | Docker · Docker Compose · Caddy · rclone backups |

---

## 👋 About this project

I designed and built Power Fitness end to end, on my own:

- **Product thinking:** started from how a gym actually works (the front desk, the owner, trainers, members) and turned that into roles, business rules and a phased plan, then kept refining it from feedback: owner-only money, part payments, members without an email, Arabic-first data.
- **Backend:** a layered ASP.NET Core 10 API with EF Core and SQL Server, transactions where money is involved, an audit log, background jobs, real-time notifications and 60+ machine-readable error codes.
- **Frontend:** a bilingual (Arabic RTL / English), accessible and responsive Next.js 16 app with typed API clients generated from the OpenAPI contract.
- **Security:** threat model, rotating refresh tokens, role policies on every endpoint guarded by tests, rate limiting, CSP, upload checks and two recorded security reviews.
- **Quality and performance:** 702 automated backend tests and 11 Playwright specs, a contract snapshot, k6 load tests that took the API from 150 to 1,705 requests/s, and zero build warnings.
- **Delivery and operations:** live on Vercel + IIS, a Docker deployment kit with HTTPS, backups and restore, and a data-migration tool for moving a gym off its old system.

---

## 💻 Run it locally

**Prerequisites:** .NET 10 SDK, Node.js 20+, SQL Server (Express or Developer).

**1. API**

```bash
cd GymManagementAPI
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.;Database=GymG01DB;Trusted_Connection=true;TrustServerCertificate=true"
dotnet user-secrets set "Jwt:Key" "<any random string of 32+ characters>"
dotnet user-secrets set "SuperAdmin:Email" "<your first SuperAdmin email>"
dotnet user-secrets set "SuperAdmin:Password" "<your first SuperAdmin password>"
dotnet user-secrets set "DemoData:Password" "Demo@Gym2026"
cd ..
dotnet run --project GymManagementAPI -- --seed-demo        # optional: ~3 months of demo data
dotnet run --project GymManagementAPI --launch-profile https # https://localhost:7080/swagger
```

In Development the database is created and migrated automatically on startup.

**2. Frontend**

```bash
cd gym-web
npm install
npm run dev   # http://localhost:3000
```

See [`gym-web/README.md`](gym-web/README.md) for scripts and the folder structure.

**3. Tests**

```bash
dotnet test                 # backend integration tests (needs SQL Server)
cd gym-web && npm run test:e2e
```

Load test: see [`tools/perf/README.md`](tools/perf/README.md) (local / staging copy only).

**Or run the whole stack with Docker** (API, website, SQL Server and Caddy): see [`deploy/README.md`](deploy/README.md), section 5.

---

## 📁 Repository layout

```
GymManagementAPI/      Web API: controllers, auth, middleware, Program.cs
GymManagementBLL/      business services, DTOs, validators
GymManagementDAL/      entities, DbContext, migrations, repositories
GymManagement.Tests/   integration tests + API contract snapshots
gym-web/               Next.js frontend + Playwright e2e tests
deploy/                Docker Compose, Caddy, install / update / backup / restore / import scripts
docs/                  ARCHITECTURE.md (scaling path, performance)
tools/perf/            k6 load test, data-volume seed and runner
postman/               Postman collection + environment
.github/screenshots/   README screenshots (EN / AR)
```

---

## 🕰️ History

This project started as an **ASP.NET Core MVC** app (3-layer architecture, Identity, AutoMapper).
That version is preserved on the [`main`](https://github.com/Fady519/GymManagementSystem/tree/main) branch and the
[`v1-mvc`](https://github.com/Fady519/GymManagementSystem/tree/v1-mvc) tag.
Version 2 rebuilt it as a REST API + Next.js application, phase by phase (`phase/*` branches), keeping the same domain.

---

<div align="center">

Built by **[Fady Kaiser](https://www.linkedin.com/in/fady-kaiser/)** — Full Stack .NET Developer

<img src="https://capsule-render.vercel.app/api?type=waving&color=0:4F46E5,50:4338CA,100:1E1B4B&height=100&section=footer" width="100%"/>

</div>
