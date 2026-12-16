# Architecture

The big picture (projects, request flow, the Next.js proxy) is in the [README](../README.md#️-architecture); the
security model is in [SECURITY.md](../SECURITY.md). This document is about **running more than one copy of the API**.

## Scaling path

Every step below is optional and switched on by configuration. With none of the keys set the API behaves exactly as the
single instance in production today.

```mermaid
flowchart LR
    B["Browser"] --> V["Next.js on Vercel<br/>SSR + /api proxy"]
    B -.->|"SignalR (direct)"| LB
    V --> LB["Load balancer<br/>(IIS ARR / nginx / cloud LB)"]
    LB --> A1["API instance 1"]
    LB --> A2["API instance 2"]
    LB --> AN["API instance N"]
    A1 & A2 & AN --> SQL[("SQL Server<br/>data, DataProtection keys,<br/>sp_getapplock")]
    A1 & A2 & AN <--> R[("Redis (optional)<br/>SignalR backplane, output cache,<br/>settings-changed pub/sub, DP keys")]
    A1 & A2 & AN --> S[("Blob storage (future)<br/>+ CDN for public images")]
    SQL -.-> RR[("Read replica (future)<br/>reports / analytics")]
```

### Stage 1 — one instance (today)

MonsterASP (IIS) runs one API process, Vercel runs Next.js, SQL Server holds everything. In-memory state is fine here:
rate limits, the gym settings cache, the output cache and SignalR connections all live in that one process.

### Stage 2 — several API instances behind a load balancer

What makes this safe:

| Concern | How it is handled | Config |
|---|---|---|
| Authentication | Stateless JWT (signed with `Jwt:Key`, identical on every instance); refresh tokens are rows in SQL Server. Any instance can serve any request. | `Jwt__Key` (same value everywhere) |
| Invite / reset links | Encrypted with ASP.NET Core Data Protection. All instances must share the key ring and the application name (`GymManagementAPI`, constant). | `DataProtection__Store` = `Database` (the `DataProtectionKeys` table) or `Redis` |
| Live notifications (SignalR) | Redis backplane: a notification raised on instance 1 reaches staff connected to instance 2. Channel prefix `gym:signalr`. | `Redis__ConnectionString` |
| Public output cache | Redis output cache store instead of per-process memory: one cached copy for all instances, and evicting the `public-site` tag (settings / plan / class / trainer changes) clears it everywhere. | `Redis__ConnectionString` |
| Gym settings cache | Saving the settings clears the local copy and publishes on `gym:settings-changed`; every instance clears its copy. Without Redis the copy expires after `Caching:SettingsSeconds` (default 60 s), so a second instance is at most a minute behind. | `Redis__ConnectionString`, `Caching__SettingsSeconds` |
| Daily reminders | Every instance runs the job, but each run takes a SQL Server application lock (`sp_getapplock @Resource='gym:reminders'`, exclusive, session owned, timeout 0) on its own connection; the instance that gets it does the work, the others skip that run. The per-membership markers (`ExpiryReminderSentAt`, one "ending today" notification) stay as the second safety net. | none (always on) |
| Rate limits | Per instance (in-memory fixed windows, partitioned by the real client IP). With N instances the effective limit is up to N× the configured one; acceptable for login protection (account lockout is in the database and is global). Upgrade path: a Redis-backed limiter. | `RateLimiting__*`, `ReverseProxy__TrustForwardedHeaders` |

**Sticky sessions.** Without the Redis backplane SignalR still *connects* on any instance, but a notification sent by
instance 1 only reaches clients connected to instance 1. In addition the SignalR handshake is two requests (`negotiate`,
then the connection with the returned id): with WebSockets and `skipNegotiation: false` (our client) the second request
must hit the same instance, and the Server-Sent Events / long-polling fallbacks send *every* poll to the instance that
holds the connection. So without Redis the load balancer needs session affinity (ARR affinity cookie / `ip_hash`) for
`/hubs/*`; with the backplane affinity is still recommended for the long-polling fallback, but messages are no longer lost.

**Forwarded headers.** `UseForwardedHeaders` runs first in the pipeline (before logging, HTTPS redirection and the rate
limiter), with `ForwardLimit = 1` and the known proxies cleared (Vercel's IPs are not fixed), so the rate limiter
partitions by the client IP that the last proxy added. If a load balancer sits between Vercel and the API, it adds its
own hop: raise `ForwardLimit` to 2 or list the load balancer in `KnownProxies` (code change in `Program.cs`) — otherwise
every request would look like it comes from Vercel. Covered by tests (`ScaleOutTests.RefreshLimit_*`,
`AuthEndpointsTests.BehindProxy_*`).

**Other in-memory state reviewed**

| State | Decision |
|---|---|
| `GymSettingsCache` (singleton) | Short lifetime + Redis invalidation (above). |
| Output cache (`public-site`) | In memory per instance without Redis (each instance may serve its copy until it expires); Redis store with it. |
| Rate limiter partitions | Per instance, documented above. |
| `StaffNotifier` / SignalR groups | Covered by the Redis backplane. |
| `GymTimeZone`, `SystemClock`, `SmtpEmailSender` (singletons) | Stateless / read-only. |
| `FakePaymentGateway` secret (static, random per process) | Demo-only gateway (refused in Production by default). A fake "payment result" signed on one instance fails on another; use one instance (or affinity) for the Fake sandbox. Paymob uses the configured HMAC secret and works on any instance. |
| Static `Error` / mapping / list fields | Immutable. |

### Stage 3 — uploads in blob storage + CDN

All writes, reads and deletes of uploaded files go through `IFileStorage` (public images) and `IPrivateFileStorage`
(payment proofs); no service touches the folders directly. Today they are `LocalFileStorage` / `LocalPrivateFileStorage`
on the server's disk, which does **not** work with several instances unless the folder is a shared network drive.

The path: an Azure Blob / S3 implementation of both interfaces (registered in `ServiceCollectionExtensions` instead of
the local ones). Public images (`members/`, `trainers/`, `users/`, `branding/`) go to a public container behind a CDN,
and `IFileStorage` returns the CDN URL instead of `/uploads/...`; the `UseStaticFiles("/uploads")` block in `Program.cs`
(the only code that reads the local folder besides `LocalFileStorage`) is then removed. File names are random and never
reused, so the CDN can cache them for a long time. Payment proofs stay in a **private** container: they keep being
streamed by the API to staff and their owner (as today), or the API hands out short-lived signed URLs.

### Stage 4 — the database

- **Indexes and query fixes** for the hot paths (see the Phase 7 performance work) and **EF Core retry on failure**
  for transient SQL errors.
- **Connection pooling** is on by default in `Microsoft.Data.SqlClient`; with N instances the pool size per instance
  (`Max Pool Size`, default 100) × N must stay below what the SQL Server tier allows.
- **Read replica (future):** a second, read-only connection string (e.g. `ConnectionStrings:ReadOnly` with
  `ApplicationIntent=ReadOnly`) used by reports, analytics and exports, which are read-heavy and tolerate seconds of lag.
  Not implemented yet.
- Background jobs that must run once already use `sp_getapplock`; any new scheduled job should do the same.

## Configuration keys added for scaling

| Key (environment variable) | Default | Meaning |
|---|---|---|
| `DataProtection__Store` | `FileSystem` | Where the Data Protection key ring lives: `FileSystem` (with `DataProtection__KeysPath` if set, as before), `Database` (`DataProtectionKeys` table, migration `DataProtectionKeys`) or `Redis` (key `gym:dataprotection-keys`, needs `Redis__ConnectionString`). Use `Database` or `Redis` with more than one instance. |
| `Redis__ConnectionString` | *(empty = off)* | StackExchange.Redis connection string, e.g. `my-redis:6380,password=...,ssl=true`. When set: SignalR backplane, Redis output cache store, `gym:settings-changed` pub/sub. The API still starts if Redis is down (`abortConnect=false`). |
| `Caching__SettingsSeconds` | `60` | Lifetime of each instance's in-memory copy of the gym settings (was a fixed 5 minutes). |

> [!NOTE]
> Switching `DataProtection__Store` on a running system starts a new key ring: invite / reset links sent before the
> switch stop working (people can ask for a new link). Do it once, when the second instance is added.

## Performance

Measured with the reproducible load test in `tools/perf` (5,000 members, 18,000 payments, 50,000 check-ins):
**150 → 867 requests/s, p95 735 → 117 ms, 0 errors** (details and per-endpoint numbers in `tools/perf/README.md`).

- **Public output cache**: the anonymous landing-page endpoints (`/api/public/*`, plans, programs, schedule) are cached
  for `Caching:PublicSeconds` (60 s) under the tag `public-site`; every successful change on settings, plans, sessions,
  bookings, trainers, programs or accounts evicts the tag before the response is sent, so the website's own
  `public-site` cache tag (refreshed from the settings page) never reads stale data. Signed-in requests are never cached.
  With several instances the store is Redis when `Redis:ConnectionString` is set, otherwise per instance (bounded by the 60 s lifetime).
- **Compression**: Brotli / gzip (fastest level) for JSON, except `/api/auth/*`, the hub and uploads.
- **Database**: pooled DbContexts; retry on transient SQL errors (`Database:RetryCount`, default 5; never inside a
  transaction the code opened); `Database:CommandTimeoutSeconds` (30). Covering indexes for the running-membership check,
  revenue sums, check-ins per day and the members list sorts (migration `PerformanceIndexes`). Day / month grouping in the
  gym's time zone is done on UTC quarter-hour buckets (cheap integer GROUP BY) instead of `AT TIME ZONE` per row.
- **Lists** are paged on the server with `pageSize` capped at 100 everywhere.
- **Expensive reads** (reports, exports) have a per-user rate limit (`RateLimiting:ExpensivePermitLimit`, 20 / minute).
- **Background job**: the daily reminder run takes a SQL application lock, so it never overlaps across instances.
