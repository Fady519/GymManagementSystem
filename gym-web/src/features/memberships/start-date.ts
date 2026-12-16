import { useState } from "react";
import type { useTranslations } from "next-intl";
import { z } from "zod";
import { useGymRules } from "@/features/gym/gym-context";
import { useGymTime } from "@/hooks/use-gym-time";
import { addDays } from "@/lib/gym-time";

/**
 * The start date of a new membership (sell, renew, member payment requests).
 *
 * Dates are plain gym-local calendar days ("YYYY-MM-DD", what <input type="date"> gives). The API
 * allows today <= start <= today + MaxStartDelayDays (a gym business rule, see the settings) and
 * treats a missing date as "today" (the membership starts right away, as before).
 */

/** Used while the gym settings can't be loaded (the same default as the API). */
export const DEFAULT_MAX_START_DELAY_DAYS = 30;

/** Whole calendar days from one plain date to another ("2026-10-10" -> "2026-10-13" = 3). */
export function daysBetween(from: string, to: string): number {
  const [fy, fm, fd] = from.split("-").map(Number);
  const [ty, tm, td] = to.split("-").map(Number);
  return Math.round((Date.UTC(ty, tm - 1, td) - Date.UTC(fy, fm - 1, fd)) / 86_400_000);
}

export type StartDateWindow = {
  /** Today in the gym's time zone. */
  today: string;
  /** The latest allowed start. */
  max: string;
  /** MaxStartDelayDays from the gym rules. */
  maxDays: number;
};

/**
 * Today (gym time) and the latest allowed start, read once when the form opens so the
 * default and the limits don't move while somebody is filling it in.
 */
export function useStartDateWindow(): StartDateWindow {
  const gt = useGymTime();
  const rules = useGymRules();
  const maxDays = rules.maxStartDelayDays ?? DEFAULT_MAX_START_DELAY_DAYS;
  const [today] = useState(() => gt.today());
  return { today, max: addDays(today, maxDays), maxDays };
}

export type StartDateProblem = "required" | "past" | "tooLate";

/** What is wrong with a picked start date, or null when it is allowed. */
export function startDateProblem(
  value: string,
  range: Pick<StartDateWindow, "today" | "max">,
): StartDateProblem | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value) || addDays(value, 0) !== value) return "required";
  if (value < range.today) return "past";
  if (value > range.max) return "tooLate";
  return null;
}

/**
 * The value for the API: null for "today" (the membership starts right away, exactly as before),
 * the date otherwise.
 */
export function startDateForApi(value: string, today: string): string | null {
  return value && value > today ? value : null;
}

/** The last day of a membership that starts on `start` and lasts `durationDays` days. */
export function endDateOf(start: string, durationDays: number): string {
  return addDays(start, durationDays);
}

export type StartDateErrorText = ReturnType<typeof useTranslations<"StartDate.errors">>;

/** The form rule for the start date (pass the "StartDate.errors" translator). */
export function startDateSchema(t: StartDateErrorText, range: StartDateWindow) {
  return z.string().superRefine((value, ctx) => {
    const problem = startDateProblem(value, range);
    if (!problem) return;
    ctx.addIssue({
      code: "custom",
      message: problem === "tooLate" ? t("tooLate", { count: range.maxDays }) : t(problem),
    });
  });
}

/** The API codes about the start date (admin sell/renew and member requests). */
export const START_DATE_CODES = [
  "Membership.StartDateInPast",
  "Membership.StartDateTooLate",
] as const;
