import { useMemo } from "react";
import { useLocale, useTranslations } from "next-intl";
import { useGymTimeZone } from "@/hooks/use-gym-time";
import {
  dayPart,
  formatClassTime,
  formatDate,
  formatDateTime,
  formatDay,
  formatDayMonth,
  formatLongDay,
  formatMoney,
  formatNumber,
  formatTime,
  formatWeekday,
} from "@/lib/format";
import { isolateLtr } from "@/lib/bidi";

/**
 * The formatters from lib/format, already set to the current language and to the gym's time zone
 * (from the gym settings, see useGymTimeZone), plus the ones that need words ("3 months",
 * "Good morning"). Works in client components and in non-async server components.
 *
 *   const f = useFormat();
 *   f.money(1200)    // "EGP 1,200"  |  "1,200 ج.م."
 *   f.duration(90)   // "3 months"   |  "3 أشهر"
 */
export function useFormat() {
  const locale = useLocale();
  const t = useTranslations("Format");
  const timeZone = useGymTimeZone();

  return useMemo(() => {
    const zone = { locale, timeZone };
    return {
      locale,
      /** The gym's IANA time zone, e.g. "Africa/Cairo" (for one-off Intl formatters). */
      timeZone,
      money: (amount: number) => formatMoney(amount, locale),
      number: (value: number) => formatNumber(value, locale),
      /**
       * "31%" kept as one left-to-right unit. Inside Arabic text a bare "%" would otherwise
       * jump to the other side of the number ("%31").
       */
      percent: (value: number) => isolateLtr(`${formatNumber(value, locale)}%`),
      date: (utc: string | Date) => formatDate(utc, zone),
      /**
       * A plain calendar day "YYYY-MM-DD" (a DateOnly from the API or an <input type="date"> value),
       * e.g. "7 Oct 2026". No time zone math: the day is shown as it is.
       */
      plainDate: (date: string) => formatDate(`${date}T00:00:00Z`, { locale, timeZone: "UTC" }),
      dateTime: (utc: string | Date) => formatDateTime(utc, zone),
      day: (utc: string | Date) => formatDay(utc, zone),
      longDay: (utc: string | Date) => formatLongDay(utc, zone),
      weekday: (utc: string | Date) => formatWeekday(utc, zone),
      dayMonth: (utc: string | Date) => formatDayMonth(utc, zone),
      time: (utc: string | Date) => formatTime(utc, zone),
      classTime: (utc: string | Date) => formatClassTime(utc, zone),
      days: (count: number) => t("days", { count }),
      /** A plan length in words: 30 -> "1 month", 365 -> "1 year", 10 -> "10 days". */
      duration: (days: number) =>
        days === 365
          ? t("years", { count: 1 })
          : days % 30 === 0
            ? t("months", { count: days / 30 })
            : t("days", { count: days }),
      /** Browser only: uses the clock. */
      greeting: (now?: Date) => t(`greeting.${dayPart(timeZone, now)}`),
    };
  }, [locale, t, timeZone]);
}
