import type { NextConfig } from "next";
import createNextIntlPlugin from "next-intl/plugin";

// Tells next-intl where the per-request language config lives.
const withNextIntl = createNextIntlPlugin("./src/i18n/request.ts");

// Where the ASP.NET Core API runs. Only the Next.js server uses it (for the rewrites below),
// so the browser always talks to one origin and no CORS setup is needed.
const apiUrl = (process.env.API_URL || process.env.NEXT_PUBLIC_API_DIRECT_URL || "https://localhost:7080").trim().replace(/\/+$/, "");

const isProd = process.env.NODE_ENV === "production";

// The API's public address for the browser's DIRECT connection to the live notifications hub
// (/hubs/notifications): Vercel's rewrites can't carry WebSockets. Normally the same host as API_URL,
// so that is the default; set NEXT_PUBLIC_API_DIRECT_URL when the browser must use another address.
// Inlined into the client bundle at build time (see `env` below and src/lib/api-direct.ts).
const apiDirectUrl = (process.env.NEXT_PUBLIC_API_DIRECT_URL || apiUrl).trim().replace(/\/+$/, "");

/** "https://api.example.com wss://api.example.com" (or http/ws locally), for connect-src. */
function hubSources(url: string): string {
  try {
    const origin = new URL(url).origin;
    return `${origin} ${origin.replace(/^http/, "ws")}`;
  } catch {
    return "";
  }
}

/**
 * Content-Security-Policy for every page.
 *
 * - script-src needs 'unsafe-inline': Next.js streams its RSC payload and bootstrap code as inline
 *   <script> tags (plus next-themes' no-flash script). The alternative, a per-request nonce set in
 *   the proxy, forces every page to render dynamically, which turns off the static shells of Cache
 *   Components / PPR (cacheComponents: true). React escapes all text and the only
 *   dangerouslySetInnerHTML uses are escaped JSON-LD and a validated #RRGGBB colour, so XSS is
 *   handled at the source; the CSP still blocks scripts from any other origin, plugins, framing,
 *   <base> hijacking and form posts to other sites.
 * - 'unsafe-eval' only in development (React's dev tools/error overlay need it).
 * - Everything the browser loads is same-origin: /api and /uploads go through the rewrites below,
 *   fonts are self-hosted (next/font + public/fonts), images are /uploads, /_next/image or data:
 *   previews of picked photos. blob: covers object URLs (Excel/CSV downloads).
 * - connect-src also allows the API origin itself (https + wss), and nothing else: the staff live
 *   notifications hub connects there directly (WebSockets, with SSE / long-polling fallback).
 * - frame-src: the click-to-load Google Maps embed (contact section).
 * - media-src: the QR scanner shows the camera via video.srcObject (allowed by 'self' + blob:).
 */
const csp = [
  "default-src 'self'",
  `script-src 'self' 'unsafe-inline'${isProd ? "" : " 'unsafe-eval'"}`,
  "style-src 'self' 'unsafe-inline'",
  "img-src 'self' data: blob:",
  "font-src 'self' data:",
  `connect-src 'self' ${hubSources(apiDirectUrl)}`.trim(),
  "frame-src https://www.google.com https://google.com https://maps.google.com",
  "media-src 'self' blob:",
  "worker-src 'self' blob:",
  "manifest-src 'self'",
  "object-src 'none'",
  "base-uri 'self'",
  "form-action 'self'",
  "frame-ancestors 'none'",
  ...(isProd ? ["upgrade-insecure-requests"] : []),
].join("; ");

const securityHeaders = [
  { key: "Content-Security-Policy", value: csp },
  { key: "X-Frame-Options", value: "DENY" },
  { key: "X-Content-Type-Options", value: "nosniff" },
  { key: "Referrer-Policy", value: "strict-origin-when-cross-origin" },
  // camera=(self): the QR check-in scanner (dashboard/check-in) needs it. (interest-cohort /
  // browsing-topics are left out: Edge and Firefox don't know them and log a console error.)
  {
    key: "Permissions-Policy",
    value: "camera=(self), microphone=(), geolocation=(), payment=(), usb=()",
  },
  // Browsers ignore HSTS on plain http, so this only takes effect behind HTTPS in production.
  ...(isProd
    ? [{ key: "Strict-Transport-Security", value: "max-age=63072000; includeSubDomains" }]
    : []),
];

const nextConfig: NextConfig = {
  // NEXT_OUTPUT=standalone (set by deploy/web.Dockerfile) builds a self-contained server for the Docker image.
  // Vercel and local builds leave it unset.
  output: process.env.NEXT_OUTPUT === "standalone" ? "standalone" : undefined,
  // NEXT_DIST_DIR lets a second local server (e.g. `next dev` for testing) run next to `next start`
  // without both writing to .next.
  distDir: process.env.NEXT_DIST_DIR || ".next",
  cacheComponents: true,
  partialPrefetching: true,
  poweredByHeader: false,
  env: { NEXT_PUBLIC_API_DIRECT_URL: apiDirectUrl },
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
  // The browser calls /api/... on the Next.js origin and Next.js forwards it to the API.
  // Same origin = the refresh-token cookie is first-party and works without CORS.
  async rewrites() {
    return [
      { source: "/api/:path*", destination: `${apiUrl}/api/:path*` },
      { source: "/uploads/:path*", destination: `${apiUrl}/uploads/:path*` },
    ];
  },
  // When several entries set the same header for a path, the LAST one wins, so the specific
  // entries come after the site-wide one.
  async headers() {
    return [
      { source: "/:path*", headers: securityHeaders },
      // Files in public/ are revalidated on every visit by default. The font files never change (a new
      // version would get a new file name), so the browser may keep them for a year without asking.
      {
        source: "/fonts/:file*",
        headers: [{ key: "Cache-Control", value: "public, max-age=31536000, immutable" }],
      },
      // Uploaded files (photos, logo, hero image) are only ever shown as images. If someone managed
      // to upload an HTML/SVG file, opening it directly must not run anything on our origin.
      // (Their caching is set by the API, whose response headers win through the rewrite:
      // "public, max-age=86400" - the names are random GUIDs that are never reused.)
      {
        source: "/uploads/:path*",
        headers: [
          { key: "X-Content-Type-Options", value: "nosniff" },
          { key: "Content-Security-Policy", value: "default-src 'none'; sandbox" },
        ],
      },
      // The built-in pictures in public/images keep their names when they are replaced in a new
      // release, so they are not immutable: a day fresh, then served from cache while re-checked.
      {
        source: "/images/:file*",
        headers: [
          { key: "Cache-Control", value: "public, max-age=86400, stale-while-revalidate=604800" },
        ],
      },
    ];
  },
};

export default withNextIntl(nextConfig);
