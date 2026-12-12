import { useLocale } from "next-intl";
import { useCallback } from "react";

/**
 * Picks the text for the page language from an English/Arabic pair saved by the admin
 * (plan, program and class texts, gym marketing texts, plan features, coach bios, special-hours labels):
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

/** Like {@link localized}, but always a string ("" when both languages are empty). */
export function localizedText(
  locale: string,
  en: string | null | undefined,
  ar: string | null | undefined,
): string {
  return localized(locale, en, ar) ?? "";
}

/**
 * The current page language's picker: `const l = useLocalized(); l(plan.name, plan.nameAr)`.
 * Returns "" when both languages are empty.
 */
export function useLocalized() {
  const locale = useLocale();
  // Stable per language, so it can sit in useMemo/useCallback dependency lists.
  return useCallback(
    (en: string | null | undefined, ar: string | null | undefined) => localizedText(locale, en, ar),
    [locale],
  );
}

/** "en" or "ar": the language the user's emails are sent in, taken from the page language. */
export function preferredLanguage(locale: string): "en" | "ar" {
  return locale === "ar" ? "ar" : "en";
}
