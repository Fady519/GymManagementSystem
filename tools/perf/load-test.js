// Load test for the Power Fitness API (k6: https://k6.io).
//
//   k6 run tools/perf/load-test.js                                  # against https://localhost:7090
//   k6 run -e BASE_URL=https://localhost:7080 -e VUS=30 -e DURATION=45s tools/perf/load-test.js
//
// Three scenarios run at the same time:
//   public   - anonymous visitors: gym info, plans, schedule, coaches, stats (what the landing page needs)
//   staff    - signed-in admins: dashboard KPIs + charts, members list + search, sessions, payments,
//              payment-request inbox, check-in log, a 30-day report
//   login    - a steady trickle of logins (password hashing is deliberately slow; the auth rate limit
//              must be raised on the test API: RateLimiting__AuthPermitLimit=100000)
// Every request is tagged with its endpoint name, so the summary has p95 per endpoint.
// Run it only against a local / staging copy, never production.
import http from "k6/http";
import { check, group } from "k6";
import { Trend } from "k6/metrics";

const BASE = __ENV.BASE_URL || "https://localhost:7090";
const VUS = Number(__ENV.VUS || 20);
const DURATION = __ENV.DURATION || "30s";
const ADMIN_EMAIL = __ENV.ADMIN_EMAIL || "admin@demo.gym";
const PASSWORD = __ENV.PASSWORD || "Demo@Gym2026";

// k6 needs every custom metric declared up front (init context).
const ENDPOINT_NAMES = [
  "public_gym", "plans", "public_trainers", "public_stats", "schedule",
  "analytics_summary", "analytics_revenue", "analytics_growth", "analytics_plans",
  "members_list", "members_search", "members_page_100", "memberships_list", "expiring_soon",
  "sessions_list", "payments_list", "payments_summary", "payment_requests", "payment_request_counts",
  "check_ins", "report_30d", "login",
];
const endpoints = Object.fromEntries(ENDPOINT_NAMES.map((n) => [n, new Trend(`ep_${n}`, true)]));
function trend(name) {
  return endpoints[name];
}

export const options = {
  insecureSkipTLSVerify: true,
  discardResponseBodies: false,
  scenarios: {
    public: { executor: "constant-vus", vus: VUS, duration: DURATION, exec: "publicSite" },
    staff: { executor: "constant-vus", vus: Math.max(1, Math.round(VUS / 2)), duration: DURATION, exec: "staff" },
    login: { executor: "constant-arrival-rate", rate: 2, timeUnit: "1s", duration: DURATION, preAllocatedVUs: 4, exec: "login" },
  },
  thresholds: {
    http_req_failed: ["rate<0.01"],
    "http_req_duration{scenario:public}": ["p(95)<500"],
    "http_req_duration{scenario:staff}": ["p(95)<1000"],
  },
};

function iso(d) {
  return d.toISOString().slice(0, 10);
}

function get(name, path, token) {
  const params = { tags: { name }, headers: token ? { Authorization: `Bearer ${token}` } : {} };
  const res = http.get(`${BASE}${path}`, params);
  trend(name).add(res.timings.duration);
  check(res, { [`${name} 200`]: (r) => r.status === 200 });
  return res;
}

export function setup() {
  const res = http.post(`${BASE}/api/auth/login`, JSON.stringify({ email: ADMIN_EMAIL, password: PASSWORD }), {
    headers: { "Content-Type": "application/json" },
  });
  if (res.status !== 200) throw new Error(`admin login failed: ${res.status} ${res.body}`);
  return { token: res.json("accessToken") };
}

export function publicSite() {
  group("public", () => {
    const now = new Date();
    const week = new Date(now.getTime() + 7 * 86400000);
    get("public_gym", "/api/public/gym");
    get("plans", "/api/plans");
    get("public_trainers", "/api/public/trainers");
    get("public_stats", "/api/public/stats");
    get("schedule", `/api/sessions?from=${now.toISOString()}&to=${week.toISOString()}&pageSize=100`);
  });
}

const searches = ["Ahmed", "Nour", "Hassan", "015000", "perf12", "Mariam"];

export function staff(data) {
  const t = data.token;
  const today = new Date();
  const monthAgo = new Date(today.getTime() - 30 * 86400000);
  group("staff", () => {
    get("analytics_summary", "/api/analytics/summary", t);
    get("analytics_revenue", "/api/analytics/revenue", t);
    get("analytics_growth", "/api/analytics/members-growth", t);
    get("analytics_plans", "/api/analytics/plans-distribution", t);
    get("members_list", "/api/members?page=1&pageSize=20", t);
    get("members_search", `/api/members?search=${searches[__ITER % searches.length]}&pageSize=20`, t);
    get("members_page_100", "/api/members?page=100&pageSize=20", t);
    get("memberships_list", "/api/memberships?pageSize=20", t);
    get("expiring_soon", "/api/memberships/expiring-soon", t);
    get("sessions_list", "/api/sessions?pageSize=20", t);
    get("payments_list", "/api/payments?pageSize=20", t);
    get("payments_summary", "/api/payments/summary", t);
    get("payment_requests", "/api/payment-requests?pageSize=20", t);
    get("payment_request_counts", "/api/payment-requests/counts", t);
    get("check_ins", `/api/check-ins?from=${iso(today)}&to=${iso(today)}&pageSize=20`, t);
    if (__ITER % 5 === 0) get("report_30d", `/api/reports?from=${iso(monthAgo)}&to=${iso(today)}`, t);
  });
}

export function login() {
  const res = http.post(`${BASE}/api/auth/login`, JSON.stringify({ email: ADMIN_EMAIL, password: PASSWORD }), {
    headers: { "Content-Type": "application/json" },
    tags: { name: "login" },
  });
  trend("login").add(res.timings.duration);
  check(res, { "login 200": (r) => r.status === 200 });
}

export function handleSummary(data) {
  const rows = Object.keys(data.metrics)
    .filter((k) => k.startsWith("ep_"))
    .sort()
    .map((k) => {
      const v = data.metrics[k].values;
      return `${k.slice(3).padEnd(24)} avg ${v.avg.toFixed(1).padStart(8)} ms   p95 ${v["p(95)"].toFixed(1).padStart(8)} ms   max ${v.max.toFixed(1).padStart(8)} ms`;
    });
  const reqs = data.metrics.http_reqs.values;
  const dur = data.metrics.http_req_duration.values;
  const failed = data.metrics.http_req_failed.values.rate;
  const text = [
    `requests: ${reqs.count}   rps: ${reqs.rate.toFixed(1)}   p95: ${dur["p(95)"].toFixed(1)} ms   avg: ${dur.avg.toFixed(1)} ms   errors: ${(failed * 100).toFixed(2)}%`,
    "",
    ...rows,
    "",
  ].join("\n");
  const out = { stdout: text };
  if (__ENV.SUMMARY_FILE) out[__ENV.SUMMARY_FILE] = JSON.stringify(data, null, 2);
  return out;
}
