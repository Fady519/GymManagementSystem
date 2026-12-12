/** Same limit as GymSettingsRules.MapEmbedUrlMax in the API. */
export const MAP_EMBED_URL_MAX = 1000;

const MAP_EMBED_HOSTS = ["www.google.com", "google.com", "maps.google.com"];

/**
 * True for a Google Maps embed link, with the same rule as GymSettingsRules.IsGoogleMapsEmbed in the
 * API: https, host google.com / www.google.com / maps.google.com, and either the /maps/embed path
 * (Google Maps > Share > Embed a map) or the classic "/maps?...output=embed" form.
 * The website checks it again before rendering the <iframe>, so no other site can ever be framed.
 */
export function isGoogleMapsEmbed(value: string | null | undefined): value is string {
  if (!value) return false;
  let url: URL;
  try {
    url = new URL(value.trim());
  } catch {
    return false;
  }
  if (url.protocol !== "https:" || url.username || url.password || url.port) return false;
  if (!MAP_EMBED_HOSTS.includes(url.hostname.toLowerCase())) return false;
  return (
    url.pathname.startsWith("/maps/embed") ||
    (url.pathname.startsWith("/maps") && url.search.includes("output=embed"))
  );
}

/**
 * Google's "Embed a map" dialog gives a whole <iframe src="..."> snippet. When that is pasted,
 * keep only the link inside src; anything else is returned as it is.
 */
export function extractEmbedSrc(text: string): string {
  const match = /<iframe[^>]*\ssrc\s*=\s*["']([^"']+)["']/i.exec(text);
  return (match ? match[1].replace(/&amp;/g, "&") : text).trim();
}
