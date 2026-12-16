/**
 * The API's own public address, for the few things the browser must reach WITHOUT the Next.js
 * /api rewrite: the live notifications hub (WebSockets can't go through Vercel's rewrites).
 *
 * NEXT_PUBLIC_API_DIRECT_URL is inlined at build time. next.config.ts fills it in from API_URL when it
 * isn't set (the API host is normally the same), and allows its origin (https + wss) in the CSP.
 * Without a value (e.g. an unusual build), there is no live connection: the app still works and the
 * badges fall back to polling.
 */
export function apiDirectUrl(): string | null {
  const configured = process.env.NEXT_PUBLIC_API_DIRECT_URL?.trim();
  if (configured) return configured.replace(/\/+$/, "");
  return process.env.NODE_ENV === "development" ? "https://localhost:7080" : null;
}
