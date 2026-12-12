"use client";

import { useLocale, useTranslations } from "next-intl";
import { Skeleton } from "@/components/ui/skeleton";
import { useNow } from "@/hooks/use-now";
import { cn } from "@/lib/utils";
import {
  formatPlainDate,
  type HoursSource,
  openState,
  specialLabel,
} from "@/features/public-site/hours";

/**
 * "Open now · until 23:00", "Closed now · opens tomorrow at 06:00" or "Closed now · opens Saturday at
 * 06:00", from the weekly and special hours the admin saved in Gym settings (in the gym's time zone).
 * When today follows a special period (a holiday, Ramadan hours...), its label is added.
 * It depends on the clock, so it only renders in the browser (see useNow) and refreshes every minute.
 */
export function OpenNowBadge({ hours, className }: { hours: HoursSource; className?: string }) {
  const t = useTranslations("Home.openNow");
  const tDays = useTranslations("Home.days");
  const locale = useLocale();
  const now = useNow();

  if (!now) return <Skeleton className={cn("h-8 w-56 rounded-full", className)} />;

  const state = openState(hours, now);
  if (!state) return null;

  const status = state.open
    ? t("open", { time: state.closes })
    : state.when === "today"
      ? t("opensToday", { time: state.opens })
      : state.when === "tomorrow"
        ? t("opensTomorrow", { time: state.opens })
        : state.when === "later"
          ? t("opensOn", { day: tDays(state.next.day), time: state.opens })
          : t("opensOnDate", { date: formatPlainDate(state.next.date, locale), time: state.opens });

  const special = state.today.special
    ? (specialLabel(state.today.special, locale) ?? t("specialHours"))
    : null;

  return (
    <span
      className={cn(
        "inline-flex items-center gap-2 rounded-full border bg-background/70 px-3 py-1.5 text-sm font-medium backdrop-blur",
        className,
      )}
    >
      <span className="relative flex size-2.5 shrink-0">
        {state.open && (
          <span className="absolute inline-flex size-full animate-ping rounded-full bg-success opacity-60" />
        )}
        <span
          className={cn(
            "relative inline-flex size-2.5 rounded-full",
            state.open ? "bg-success" : "bg-destructive",
          )}
        />
      </span>
      <span>
        {status}
        {special && (
          <>
            {" · "}
            <bdi className="text-primary">{special}</bdi>
          </>
        )}
      </span>
    </span>
  );
}
