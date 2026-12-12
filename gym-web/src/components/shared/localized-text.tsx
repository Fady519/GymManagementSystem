"use client";

import { useLocalized } from "@/lib/localized";

/** A bilingual value (e.g. a plan name) in the page language, falling back to the other language. */
export function LocalizedText({
  en,
  ar,
}: {
  en: string | null | undefined;
  ar: string | null | undefined;
}) {
  const l = useLocalized();
  return <bdi>{l(en, ar) ?? ""}</bdi>;
}
