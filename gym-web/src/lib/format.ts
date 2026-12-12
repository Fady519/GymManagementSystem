/**
 * Date formatters take { locale, timeZone }: timeZone is the gym's (see lib/time-zone.ts), the API
 * stores UTC. In components use useFormat(), which fills both in.
 */
export type DateFormatOptions = { locale?: string; timeZone: string };

/**
 * The Intl locale for each site language. Arabic keeps Western digits (1, 2, 3) so prices,
 * phone numbers and codes look the same in both languages, as most Egyptian sites do.
 * Every formatter below takes the site language as its last argument (English by default).
 */
export function intlLocale(locale: string = "en"): string {
  return locale === "ar" ? "ar-EG-u-nu-latn" : "en-GB";
}

/** Formats money in Egyptian pounds, e.g. 1200 -> "EGP 1,200" (Arabic: "1,200 ج.م."). */
export function formatMoney(amount: number, locale?: string): string {
  return new Intl.NumberFormat(locale === "ar" ? intlLocale("ar") : "en-EG", {
    style: "currency",
    currency: "EGP",
    maximumFractionDigits: 0,
  }).format(amount);
}

/** Formats a plain number with thousands separators, e.g. 1250 -> "1,250". */
export function formatNumber(value: number, locale?: string): string {
  return new Intl.NumberFormat(intlLocale(locale)).format(value);
}

/** Price per 30 days, used to compare plans of different lengths. */
export function monthlyPrice(price: number, days: number): number {
  return Math.round((price / days) * 30);
}

/** Formats a UTC date from the API as a date in gym time, e.g. "7 Oct 2026". */
export function formatDate(utc: string | Date, { locale, timeZone }: DateFormatOptions): string {
  return new Intl.DateTimeFormat(intlLocale(locale), {
    timeZone,
    day: "numeric",
    month: "short",
    year: "numeric",
  }).format(new Date(utc));
}

/** Formats a UTC date/time from the API in gym time, e.g. "7 Oct 2026, 18:00". */
export function formatDateTime(
  utc: string | Date,
  { locale, timeZone }: DateFormatOptions,
): string {
  return new Intl.DateTimeFormat(intlLocale(locale), {
    timeZone,
    day: "numeric",
    month: "short",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
    hour12: false,
  }).format(new Date(utc));
}

/** Formats a class start for schedules, in gym time, e.g. "Thu 8 Oct · 19:00". */
export function formatClassTime(utc: string | Date, options: DateFormatOptions): string {
  return `${formatDay(utc, options)} · ${formatTime(utc, options)}`;
}

/** Formats a short day, in gym time, e.g. "Thu 8 Oct". */
export function formatDay(utc: string | Date, { locale, timeZone }: DateFormatOptions): string {
  return new Intl.DateTimeFormat(intlLocale(locale), {
    timeZone,
    weekday: "short",
    day: "numeric",
    month: "short",
  }).format(new Date(utc));
}

/** Day and short month, in gym time, e.g. "8 Oct" / "8 أكتوبر". */
export function formatDayMonth(
  utc: string | Date,
  { locale, timeZone }: DateFormatOptions,
): string {
  return new Intl.DateTimeFormat(intlLocale(locale), {
    timeZone,
    day: "numeric",
    month: "short",
  }).format(new Date(utc));
}

/** The short weekday name, in gym time, e.g. "Thu" / "الخميس". */
export function formatWeekday(utc: string | Date, { locale, timeZone }: DateFormatOptions): string {
  return new Intl.DateTimeFormat(intlLocale(locale), {
    timeZone,
    weekday: "short",
  }).format(new Date(utc));
}

/** Formats a long day, in gym time, e.g. "Thursday 8 October". */
export function formatLongDay(utc: string | Date, { locale, timeZone }: DateFormatOptions): string {
  return new Intl.DateTimeFormat(intlLocale(locale), {
    timeZone,
    weekday: "long",
    day: "numeric",
    month: "long",
  }).format(new Date(utc));
}

/** Formats only the time, in gym time, e.g. "18:00". */
export function formatTime(utc: string | Date, { locale, timeZone }: DateFormatOptions): string {
  return new Intl.DateTimeFormat(intlLocale(locale), {
    timeZone,
    hour: "2-digit",
    minute: "2-digit",
    hour12: false,
  }).format(new Date(utc));
}

const DAY_MS = 24 * 60 * 60 * 1000;

/** Whole days from now until a date (rounded up), never below 0. */
export function daysUntil(utc: string | Date, now: Date = new Date()): number {
  return Math.max(0, Math.ceil((new Date(utc).getTime() - now.getTime()) / DAY_MS));
}

/** The part of the day in gym time, used to pick the right greeting. Browser only (uses the clock). */
export function dayPart(
  timeZone: string,
  now: Date = new Date(),
): "morning" | "afternoon" | "evening" {
  const hour = Number(
    new Intl.DateTimeFormat("en-GB", {
      timeZone,
      hour: "2-digit",
      hour12: false,
    }).format(now),
  );
  if (hour >= 5 && hour < 12) return "morning";
  if (hour >= 12 && hour < 17) return "afternoon";
  return "evening";
}

/** "Fady Kaiser" -> "Fady" */
export function firstName(fullName: string): string {
  return fullName.trim().split(/\s+/)[0];
}

/** "Fady Kaiser" -> "FK", "Fady" -> "FA" (for avatars). */
export function initialsOf(fullName: string): string {
  const parts = fullName.trim().split(/\s+/);
  const letters =
    parts.length > 1 ? parts[0][0] + parts[parts.length - 1][0] : parts[0].slice(0, 2);
  return letters.toUpperCase();
}
