# Performance tooling

Reproducible load test of the API with a realistic data volume. **Only ever against a local / staging copy.**

| File | What it does |
| --- | --- |
| `seed-perf.sql` | Tops a copy of a demo database up to ~5,000 members, ~18,000 memberships + payments, 50,000 check-ins and 10,000 bookings (dates relative to today; additive, safe to re-run). |
| `run-perf-api.ps1` | Starts a published API with **Production** settings on https://localhost:7090 against that database (rate limits raised, SMTP and reminders off, a throw-away JWT key). |
| `load-test.js` | [k6](https://k6.io) script: anonymous visitors (landing-page data), signed-in staff (dashboard, lists, search, payments, payment requests, check-ins, a 30-day report) and a steady trickle of logins, all at once. Prints RPS, p95, error rate and p95 per endpoint. |

## Run it

```powershell
# 1. A copy of a seeded demo database (here: the QA database), then the extra volume
sqlcmd -S . -E -C -Q "BACKUP DATABASE GymOwnerQA TO DISK=N'perfsrc.bak' WITH INIT, COPY_ONLY"
sqlcmd -S . -E -C -Q "RESTORE DATABASE GymPerf FROM DISK=N'perfsrc.bak' WITH MOVE 'GymOwnerQA' TO N'<data>\GymPerf.mdf', MOVE 'GymOwnerQA_log' TO N'<data>\GymPerf_log.ldf'"
sqlcmd -S . -E -C -I -d GymPerf -i tools/perf/seed-perf.sql

# 2. A Release build of the API against it (Database__MigrateOnStartup=true applies new migrations first)
dotnet publish GymManagementAPI -c Release -o C:\temp\gymapi-perf
$env:Database__MigrateOnStartup = "true"
powershell -ExecutionPolicy Bypass -File tools/perf/run-perf-api.ps1 -Folder C:\temp\gymapi-perf

# 3. The load (winget install GrafanaLabs.k6)
k6 run -e VUS=20 -e DURATION=60s tools/perf/load-test.js
```

## Results (December 2026, one Windows dev machine running SQL Server, the API and k6 together)

20 visitor VUs + 10 staff VUs + 2 logins/s for 60 s, Production settings, data set above.

| | Before (`53c1172`) | Phase 7 | Phase 8 (`Caching:SummarySeconds` = 30s) |
| --- | ---: | ---: | ---: |
| Requests / s | 149.8 | 866.8 | **1704.7** |
| p95 latency (all requests) | 735.5 ms | 117.2 ms | **57.1 ms** |
| Average latency | 203.6 ms | 34.5 ms | **17.4 ms** |
| Error rate | 0.00 % | 0.00 % | **0.00 %** |

p95 per endpoint (ms):

| Endpoint | Before | Phase 7 | Phase 8 |
| --- | ---: | ---: | ---: |
| GET /api/public/gym | 400.5 | 25.3 | 17.2 |
| GET /api/public/stats | 961.3 | 24.8 | 15.7 |
| GET /api/public/trainers | 128.0 | 24.8 | 17.0 |
| GET /api/plans | 133.9 | 26.2 | 17.0 |
| GET /api/sessions (public schedule) | 241.7 | 140.6 | 65.3 |
| GET /api/analytics/summary | 2757.5 | 972.8 | **25.3** |
| GET /api/analytics/revenue | 1561.0 | 166.0 | 44.9 |
| GET /api/analytics/members-growth | 1598.5 | 376.0 | 92.6 |
| GET /api/analytics/plans-distribution | 611.6 | 268.3 | 119.7 |
| GET /api/members (page 1) | 655.4 | 156.1 | 78.1 |
| GET /api/members (page 100) | 1186.5 | 342.6 | 285.9 |
| GET /api/members?search= | 1206.7 | 674.4 | 341.1 |
| GET /api/memberships/expiring-soon | 1049.3 | 482.2 | 250.3 |
| GET /api/payments | 356.6 | 245.5 | 107.3 |
| GET /api/payments/summary | 493.9 | 243.9 | 127.0 |
| GET /api/check-ins (today) | 201.3 | 232.8 | 71.4 |
| GET /api/reports (30 days) | 3886.5 | 1628.1 | 922.7 |
| POST /api/auth/login | 1440.8 | 703.0 | 347.0 |

What changed (see the commits `perf(...)`): an output cache for the anonymous landing-page endpoints (60 s, evicted on
every change), Brotli/gzip responses, covering indexes for the "running membership" check, revenue sums, check-ins
per day and the members list sorts, revenue / growth grouped by UTC quarter hour instead of `AT TIME ZONE` per row,
pooled DbContexts, fewer report queries, and (Phase 8) a 30 s per-instance single-flight cache for `/api/analytics/summary`
(`Caching:SummarySeconds`). The closed-loop load means faster responses also allow more requests, so
RPS and latency improve together. Login stays deliberately expensive (password hashing).
