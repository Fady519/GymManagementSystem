/**
 * Picks the text for the page language from an English/Arabic pair saved by the admin
 * (gym marketing texts, plan features, coach bios, special-hours labels):
 * the page language first, then the other language, then null (the caller shows a neutral default).
 */
export function localized(
  locale: string,
  en: string | null | undefined,
  ar: string | null | undefined,
): string | null {
  const [first, second] = locale === "ar" ? [ar, en] : [en, ar];
  return first?.trim() || second?.trim() || null;
}
