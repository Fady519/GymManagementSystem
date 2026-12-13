/**
 * Returns the link only when it is an absolute http(s) URL, otherwise null.
 *
 * Links typed by an admin (Facebook, Instagram, "Open in Google Maps"...) end up in href attributes.
 * The API validates them too, but a "javascript:" or "data:" link would run code in the visitor's
 * browser, so the website checks again right before rendering: anything else is simply not shown.
 */
export function safeHttpUrl(value: string | null | undefined): string | null {
  if (!value) return null;
  const trimmed = value.trim();
  let url: URL;
  try {
    url = new URL(trimmed);
  } catch {
    return null;
  }
  if (url.protocol !== "https:" && url.protocol !== "http:") return null;
  if (url.username || url.password) return null;
  return url.href;
}
