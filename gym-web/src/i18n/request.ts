import { hasLocale } from "next-intl";
import { getRequestConfig } from "next-intl/server";
import { notFound } from "next/navigation";
import * as rootParams from "next/root-params";
import { routing } from "@/i18n/routing";
import { getGymSettings } from "@/features/public-site/api";
import { resolveTimeZone } from "@/lib/time-zone";

/**
 * Runs on the server for every render: picks the language and loads its messages.
 * The language comes from the [locale] part of the URL (read with next/root-params),
 * which keeps pages eligible for static rendering (no cookies or headers are read here).
 */
export default getRequestConfig(async ({ locale }) => {
  if (!locale) {
    const fromUrl = await rootParams.locale();
    if (!hasLocale(routing.locales, fromUrl)) notFound();
    locale = fromUrl;
  }

  return {
    locale,
    messages: (await import(`../../messages/${locale}.json`)).default,
    // All times on the site are shown in the gym's time zone (from the cached gym settings), whatever
    // the visitor's device says. NextIntlClientProvider passes it on to the browser (useGymTimeZone).
    timeZone: resolveTimeZone((await getGymSettings())?.timeZoneId),
    // Arabic pages use Western digits (1, 2, 3) like lib/format.ts ("ar-EG-u-nu-latn"), so numbers in
    // messages must not fall back to the browser's default for "ar" (Arabic-Indic ١٢٣ in many browsers).
    // ICU plurals in ar.json write the number as {count, number, latn} instead of "#" for this reason:
    // "#" can't take options, a named format can.
    formats: {
      number: {
        latn: { numberingSystem: "latn" },
      },
    },
  };
});
