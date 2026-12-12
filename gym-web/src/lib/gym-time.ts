/**
 * Gym time <-> UTC.
 *
 * The API only accepts and returns UTC ("2026-10-10T16:00:00Z"). People at the gym think in
 * the gym's local time ("Saturday 19:00"), in the time zone from the gym settings (see
 * lib/time-zone.ts). Zones like Egypt's use summer time part of the year, so we never add a fixed
 * number of hours: we ask the time-zone database (Intl) what the offset is on that exact date.
 *
 * Plain dates are strings "YYYY-MM-DD" (what <input type="date"> gives) and times are
 * "HH:mm" (what <input type="time"> gives).
 *
 * In components, use useGymTime() (hooks/use-gym-time.ts): it returns gymTime() for the gym's zone.
 */

const partsFormatters = new Map<string, Intl.DateTimeFormat>();

function partsFormatter(timeZone: string): Intl.DateTimeFormat {
  let formatter = partsFormatters.get(timeZone);
  if (!formatter) {
    formatter = new Intl.DateTimeFormat("en-GB", {
      timeZone,
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
      hour: "2-digit",
      minute: "2-digit",
      hour12: false,
    });
    partsFormatters.set(timeZone, formatter);
  }
  return formatter;
}

type ZonedParts = { year: number; month: number; day: number; hour: number; minute: number };

/** The local calendar date and clock time of a moment in a time zone. */
function zonedParts(utc: string | Date, timeZone: string): ZonedParts {
  const parts: Record<string, number> = {};
  for (const part of partsFormatter(timeZone).formatToParts(new Date(utc))) {
    if (part.type !== "literal") parts[part.type] = Number(part.value);
  }
  return {
    year: parts.year,
    month: parts.month,
    day: parts.day,
    // Some browsers write midnight as "24".
    hour: parts.hour === 24 ? 0 : parts.hour,
    minute: parts.minute,
  };
}

const pad = (n: number) => String(n).padStart(2, "0");

/** How many minutes the zone is ahead of UTC at that moment (e.g. Cairo: 120 in winter, 180 in summer). */
function offsetMinutes(utcMs: number, timeZone: string): number {
  const p = zonedParts(new Date(utcMs), timeZone);
  const asIfUtc = Date.UTC(p.year, p.month - 1, p.day, p.hour, p.minute);
  return Math.round((asIfUtc - utcMs) / 60_000);
}

/** Date/time helpers bound to one time zone (the gym's). */
export type GymTime = ReturnType<typeof gymTime>;

export function gymTime(timeZone: string) {
  const toInputs = (utc: string | Date): { date: string; time: string } => {
    const p = zonedParts(utc, timeZone);
    return {
      date: `${p.year}-${pad(p.month)}-${pad(p.day)}`,
      time: `${pad(p.hour)}:${pad(p.minute)}`,
    };
  };

  return {
    timeZone,

    /** "2026-10-10" + "19:00" in gym time -> the UTC ISO string the API expects ("...Z"). */
    toUtc(date: string, time = "00:00"): string {
      const [y, m, d] = date.split("-").map(Number);
      const [hh, mm] = time.split(":").map(Number);
      const wallAsUtc = Date.UTC(y, m - 1, d, hh, mm);
      // First guess with the offset of that wall time, then correct once in case the guess
      // landed on the other side of a summer-time change.
      let utc = wallAsUtc - offsetMinutes(wallAsUtc, timeZone) * 60_000;
      utc = wallAsUtc - offsetMinutes(utc, timeZone) * 60_000;
      return new Date(utc).toISOString();
    },

    /** A UTC moment -> the gym-time values for the form inputs: { date: "2026-10-10", time: "19:00" }. */
    toInputs,

    /** The gym-local calendar day of a moment, "YYYY-MM-DD" (handy for grouping by day). */
    dayKey(utc: string | Date): string {
      return toInputs(utc).date;
    },

    /** Today's date in gym time, "YYYY-MM-DD". */
    today(now: Date = new Date()): string {
      return toInputs(now).date;
    },

    /** Minutes since gym-local midnight, e.g. 19:30 -> 1170 (used to place classes on the calendar). */
    minuteOfDay(utc: string | Date): number {
      const p = zonedParts(utc, timeZone);
      return p.hour * 60 + p.minute;
    },
  };
}

/** "2026-10-10" + 3 days -> "2026-10-13". Plain calendar math, no time zones involved. */
export function addDays(date: string, days: number): string {
  const [y, m, d] = date.split("-").map(Number);
  const next = new Date(Date.UTC(y, m - 1, d + days));
  return `${next.getUTCFullYear()}-${pad(next.getUTCMonth() + 1)}-${pad(next.getUTCDate())}`;
}

/** 0 = Sunday ... 6 = Saturday, for a plain date. */
export function weekdayOf(date: string): number {
  const [y, m, d] = date.split("-").map(Number);
  return new Date(Date.UTC(y, m - 1, d)).getUTCDay();
}

/** True for a real "YYYY-MM-DD" date (used to check values read from the URL). */
export function isPlainDate(value: string): boolean {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
  return addDays(value, 0) === value;
}

/** In Egypt the working week starts on Saturday, so the calendar does too. */
export const WEEK_START_DAY = 6;

/** The Saturday on or before a date. */
export function startOfWeek(date: string): string {
  const back = (weekdayOf(date) - WEEK_START_DAY + 7) % 7;
  return addDays(date, -back);
}

/** First day of the month of a date: "2026-10-17" -> "2026-10-01". */
export function startOfMonth(date: string): string {
  return `${date.slice(0, 8)}01`;
}
