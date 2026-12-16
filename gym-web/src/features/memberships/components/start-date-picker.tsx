"use client";

import { CalendarClock } from "lucide-react";
import { useTranslations } from "next-intl";
import { Input } from "@/components/ui/input";
import { fieldProps } from "@/components/shared/form-field";
import {
  daysBetween,
  endDateOf,
  startDateProblem,
  type StartDateWindow,
} from "@/features/memberships/start-date";
import { useFormat } from "@/hooks/use-format";
import { addDays } from "@/lib/gym-time";
import { cn } from "@/lib/utils";

/** The quick picks, in days from today. */
const QUICK_PICKS = [
  { key: "today", days: 0 },
  { key: "tomorrow", days: 1 },
  { key: "in3Days", days: 3 },
  { key: "inWeek", days: 7 },
] as const;

type StartDatePickerProps = {
  /** The input id (put the same id on the FormField around it). */
  id: string;
  /** "YYYY-MM-DD" (gym-local). */
  value: string;
  onChange: (value: string) => void;
  /** Today and the latest allowed start (useStartDateWindow()). */
  range: StartDateWindow;
  /** The chosen plan's length: shows when the membership would end. */
  durationDays?: number | null;
  /** The FormField error, so the input is marked invalid and described by it. */
  error?: string;
  disabled?: boolean;
};

/**
 * The start date of a new membership: a date box limited to today … today + MaxStartDelayDays
 * (gym time), quick picks, and a line saying when it starts and ends. Wrap it in a FormField.
 */
export function StartDatePicker({
  id,
  value,
  onChange,
  range,
  durationDays,
  error,
  disabled = false,
}: StartDatePickerProps) {
  const t = useTranslations("StartDate");
  const f = useFormat();
  const valid = startDateProblem(value, range) === null;
  const inDays = valid ? daysBetween(range.today, value) : null;

  return (
    <div className="grid gap-2" data-testid="start-date-picker">
      <div className="flex flex-wrap items-center gap-2">
        <Input
          {...fieldProps(id, error, true)}
          type="date"
          value={value}
          min={range.today}
          max={range.max}
          required
          disabled={disabled}
          onChange={(event) => onChange(event.target.value)}
          className="w-auto min-w-40"
        />
        <div className="flex flex-wrap gap-1.5" role="group" aria-label={t("quickPicks")}>
          {QUICK_PICKS.map(({ key, days }) => {
            const date = addDays(range.today, days);
            const selected = value === date;
            return (
              <button
                key={key}
                type="button"
                disabled={disabled || days > range.maxDays}
                aria-pressed={selected}
                onClick={() => onChange(date)}
                className={cn(
                  "rounded-full border px-3 py-1 text-xs transition-colors focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none disabled:pointer-events-none disabled:opacity-40",
                  selected
                    ? "border-primary bg-primary/10 text-primary"
                    : "text-muted-foreground hover:bg-muted",
                )}
              >
                {t(`chips.${key}`)}
              </button>
            );
          })}
        </div>
      </div>
      {inDays !== null && (
        <p
          className="flex items-start gap-2 text-sm"
          data-testid="start-date-summary"
          aria-live="polite"
        >
          <CalendarClock className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden />
          <span>
            <span className="font-medium">
              {inDays === 0
                ? t("startsToday")
                : t("startsInOn", { count: inDays, date: f.plainDate(value) })}
            </span>
            {durationDays ? (
              <span className="text-muted-foreground">
                {" · "}
                {t("endsOn", { date: f.plainDate(endDateOf(value, durationDays)) })}
              </span>
            ) : null}
          </span>
        </p>
      )}
    </div>
  );
}
