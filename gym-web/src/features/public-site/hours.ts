import { intlLocale } from "@/lib/format";
import { resolveTimeZone } from "@/lib/time-zone";
import { localized } from "@/features/public-site/localized";
import type { DayOfWeek, GymSettingsResponse, SpecialHoursDto } from "@/types";

/**
 * Opening-hours logic shared by the server (JSON-LD, hours list) and the browser ("Open now" badge).
 *
 * The API sends:
 *   - openingHours: 7 rows, Saturday first, one per weekday. opensAt/closesAt are "HH:mm:ss" in the
 *     gym's local time; both null = closed that day. closesAt is always after opensAt (no overnight hours).
 *   - specialHours: date ranges (startDate..endDate inclusive, gym-local "yyyy-MM-dd") with a label,
 *     e.g. a holiday or Ramadan hours. They WIN over the weekly hours on their dates; both times null = closed.
 *
 * Every "today" / "now" is computed in the gym's time zone (settings.timeZoneId), whatever the
 * visitor's own time zone is.
 */
export type DayHours = { opens: string; closes: string } | null;

export type HoursSource = Pick<GymSettingsResponse, "openingHours" | "specialHours" | "timeZoneId">;

/** The week as the gym shows it (Saturday first, like the API). */
export const WEEK: readonly DayOfWeek[] = [
  "Saturday",
  "Sunday",
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
];

/** JavaScript's getUTCDay() order (0 = Sunday ... 6 = Saturday). */
const JS_DAYS: readonly DayOfWeek[] = [
  "Sunday",
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
  "Saturday",
];

/** "06:00:00" -> "06:00" */
export function toHHmm(time: string): string {
  return time.slice(0, 5);
}

/** "06:30:00" -> 390 (minutes after midnight). */
function toMinutes(time: string): number {
  const [h, m] = time.split(":").map(Number);
  return h * 60 + m;
}

function range(opensAt: string | null, closesAt: string | null): DayHours {
  return opensAt && closesAt ? { opens: toHHmm(opensAt), closes: toHHmm(closesAt) } : null;
}

/** The gym's IANA time zone (falls back to the app default if the settings don't have one). */
export function gymTimeZone(settings: Pick<GymSettingsResponse, "timeZoneId"> | null): string {
  return resolveTimeZone(settings?.timeZoneId);
}

/** The regular weekly hours of one weekday, or null when the gym is closed that day. */
export function weeklyHours(settings: HoursSource, day: DayOfWeek): DayHours {
  const row = settings.openingHours.find((r) => r.day === day);
  return row ? range(row.opensAt, row.closesAt) : null;
}

/** The special-hours period covering a gym-local date ("yyyy-MM-dd"), if any. */
export function specialOn(settings: HoursSource, date: string): SpecialHoursDto | null {
  // ISO dates compare correctly as strings.
  return settings.specialHours.find((s) => s.startDate <= date && date <= s.endDate) ?? null;
}

/** The weekday of a "yyyy-MM-dd" date. */
export function weekdayOf(date: string): DayOfWeek {
  return JS_DAYS[new Date(`${date}T12:00:00Z`).getUTCDay()];
}

/** "2026-10-08" + 1 -> "2026-10-09" (pure calendar maths, no time zone involved). */
export function addDays(date: string, days: number): string {
  const d = new Date(`${date}T12:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
}

export type ResolvedDay = {
  date: string;
  day: DayOfWeek;
  hours: DayHours;
  /** The special period that sets this day's hours (null = regular weekly hours). */
  special: SpecialHoursDto | null;
};

/** The real hours on a gym-local date: the special period if one covers it, else the weekly hours. */
export function hoursOnDate(settings: HoursSource, date: string): ResolvedDay {
  const day = weekdayOf(date);
  const special = specialOn(settings, date);
  return {
    date,
    day,
    special,
    hours: special ? range(special.opensAt, special.closesAt) : weeklyHours(settings, day),
  };
}

/** Today's date ("yyyy-MM-dd") and the minutes after midnight right now, in the gym's time zone. */
export function gymClock(now: Date, timeZone: string): { date: string; minutes: number } {
  const parts = new Intl.DateTimeFormat("en-US", {
    timeZone,
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: "h23",
  }).formatToParts(now);
  const get = (type: string) => parts.find((p) => p.type === type)?.value ?? "";
  return {
    date: `${get("year")}-${get("month")}-${get("day")}`,
    minutes: Number(get("hour")) * 60 + Number(get("minute")),
  };
}

export type OpenState =
  | { open: true; closes: string; today: ResolvedDay }
  | {
      open: false;
      opens: string;
      /** "later" = within the coming week (show the weekday), "date" = further away (show the date). */
      when: "today" | "tomorrow" | "later" | "date";
      next: ResolvedDay;
      today: ResolvedDay;
    };

/** How far ahead to look for the next opening (a special period can last up to 62 days). */
const LOOKAHEAD_DAYS = 70;

/** Is the gym open right now? If not, when does it open next? null = no opening found at all. */
export function openState(settings: HoursSource, now: Date = new Date()): OpenState | null {
  const { date, minutes } = gymClock(now, gymTimeZone(settings));
  const today = hoursOnDate(settings, date);

  if (today.hours) {
    if (minutes >= toMinutes(today.hours.opens) && minutes < toMinutes(today.hours.closes)) {
      return { open: true, closes: today.hours.closes, today };
    }
    if (minutes < toMinutes(today.hours.opens)) {
      return { open: false, opens: today.hours.opens, when: "today", next: today, today };
    }
  }

  // Closed for the rest of today: find the next day that opens.
  for (let offset = 1; offset <= LOOKAHEAD_DAYS; offset++) {
    const next = hoursOnDate(settings, addDays(date, offset));
    if (next.hours) {
      return {
        open: false,
        opens: next.hours.opens,
        when: offset === 1 ? "tomorrow" : offset < 7 ? "later" : "date",
        next,
        today,
      };
    }
  }
  return null;
}

export type WeekGroup = { days: DayOfWeek[]; hours: DayHours };

/**
 * The 7 weekly rows with consecutive days of identical hours merged (Saturday first), e.g.
 * [Saturday..Thursday 06:00–23:00], [Friday closed].
 */
export function groupWeek(settings: HoursSource): WeekGroup[] {
  const groups: WeekGroup[] = [];
  for (const day of WEEK) {
    const hours = weeklyHours(settings, day);
    const last = groups.at(-1);
    if (last && sameHours(last.hours, hours)) last.days.push(day);
    else groups.push({ days: [day], hours });
  }
  return groups;
}

function sameHours(a: DayHours, b: DayHours): boolean {
  return a === null || b === null ? a === b : a.opens === b.opens && a.closes === b.closes;
}

/** The special periods that haven't ended yet (all of them when today isn't known), soonest first. */
export function upcomingSpecials(settings: HoursSource, today: string | null): SpecialHoursDto[] {
  return settings.specialHours
    .filter((s) => today === null || s.endDate >= today)
    .sort((a, b) => a.startDate.localeCompare(b.startDate));
}

/** A special period's label in the page language, falling back to the other language. */
export function specialLabel(special: SpecialHoursDto, locale: string): string | null {
  return localized(locale, special.labelEn, special.labelAr);
}

// Gym-local calendar dates ("yyyy-MM-dd") are formatted at noon UTC with timeZone UTC, so the
// visitor's own time zone can never shift them to the day before or after.
const plainDate = (date: string) => new Date(`${date}T12:00:00Z`);
const dateFormat = (locale: string) =>
  new Intl.DateTimeFormat(intlLocale(locale), { day: "numeric", month: "short", timeZone: "UTC" });

/** "2026-10-08" -> "8 Oct" / "8 أكتوبر". */
export function formatPlainDate(date: string, locale: string): string {
  return dateFormat(locale).format(plainDate(date));
}

/** "2026-10-08".."2026-10-10" -> "8 Oct – 10 Oct"; a single day -> "8 Oct". */
export function formatPlainDateRange(start: string, end: string, locale: string): string {
  return start === end
    ? formatPlainDate(start, locale)
    : `${formatPlainDate(start, locale)} – ${formatPlainDate(end, locale)}`;
}
