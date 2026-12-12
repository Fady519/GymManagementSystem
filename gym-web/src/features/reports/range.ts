import { addDays, isPlainDate, startOfMonth } from "@/lib/gym-time";
import type { ReportPeriod } from "@/features/reports/api";

/**
 * The period picker of the reports page. The value is kept in the URL (?range=lastMonth,
 * or ?range=custom&from=…&to=…), so a reload, a bookmark or a shared link shows the same report.
 * The words are in the messages: Reports.ranges.{value}.
 */
export const REPORT_RANGES = ["thisMonth", "lastMonth", "30d", "thisYear", "custom"] as const;

export type ReportRange = (typeof REPORT_RANGES)[number];

export const DEFAULT_REPORT_RANGE: ReportRange = "thisMonth";

/** The API refuses longer periods. */
export const MAX_REPORT_DAYS = 366;

/** Longer periods are charted per month instead of per day (12 points read better than 365). */
export const DAILY_CHART_MAX_DAYS = 92;

export function isReportRange(value: string): value is ReportRange {
  return (REPORT_RANGES as readonly string[]).includes(value);
}

/** Days between two plain dates, both included: ("2026-10-01", "2026-10-30") -> 30. */
export function daysInclusive(from: string, to: string): number {
  return (
    Math.round((Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000) + 1
  );
}

/** Why a custom period can't be shown (message key in Reports.errors), or null when it's fine. */
export type PeriodProblem = "missing" | "order" | "tooLong";

/**
 * A picker value -> the gym-local days to ask the API for, or the reason it can't.
 * `today` is the gym's today (useGymTime().today()).
 */
export function resolveReportPeriod(
  range: ReportRange,
  customFrom: string,
  customTo: string,
  today: string,
): { period: ReportPeriod; problem: null } | { period: null; problem: PeriodProblem } {
  const monthStart = startOfMonth(today);
  switch (range) {
    case "lastMonth": {
      const lastDay = addDays(monthStart, -1);
      return { period: { from: startOfMonth(lastDay), to: lastDay }, problem: null };
    }
    case "30d":
      return { period: { from: addDays(today, -29), to: today }, problem: null };
    case "thisYear":
      return { period: { from: `${today.slice(0, 4)}-01-01`, to: today }, problem: null };
    case "custom": {
      if (!isPlainDate(customFrom) || !isPlainDate(customTo))
        return { period: null, problem: "missing" };
      if (customTo < customFrom) return { period: null, problem: "order" };
      if (daysInclusive(customFrom, customTo) > MAX_REPORT_DAYS) {
        return { period: null, problem: "tooLong" };
      }
      return { period: { from: customFrom, to: customTo }, problem: null };
    }
    default:
      return { period: { from: monthStart, to: today }, problem: null };
  }
}
