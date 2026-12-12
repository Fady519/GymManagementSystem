import { SITE_URL } from "@/lib/site";

/** The built-in images, used while the admin hasn't uploaded a logo / hero image (Gym settings). */
export const DEFAULT_LOGO = "/images/logo.jpg";
export const DEFAULT_HERO_IMAGE = "/images/hero-coach.jpg";

/** The gym's logo: the uploaded one ("/uploads/branding/...") or the built-in one. */
export function logoSrc(gym: { logoUrl: string | null } | null | undefined): string {
  return gym?.logoUrl || DEFAULT_LOGO;
}

/** The hero image: the uploaded one or the built-in one. */
export function heroImageSrc(gym: { heroImageUrl: string | null } | null | undefined): string {
  return gym?.heroImageUrl || DEFAULT_HERO_IMAGE;
}

/**
 * Uploaded files are served by the API through the /uploads rewrite (next.config.ts): next/image
 * shows them with `unoptimized` (like member photos), only the built-in files in public/ are optimized.
 */
export function isUploadedImage(src: string): boolean {
  return !src.startsWith("/images/");
}

/** An absolute link for link previews and structured data ("/uploads/x.jpg" -> "https://site/uploads/x.jpg"). */
export function absoluteImageUrl(src: string): string {
  return /^https?:\/\//i.test(src) ? src : `${SITE_URL}${src.startsWith("/") ? "" : "/"}${src}`;
}
