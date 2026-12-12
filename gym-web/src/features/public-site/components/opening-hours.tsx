"use client";

import { CalendarClock } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { useNow } from "@/hooks/use-now";
import { cn } from "@/lib/utils";
import {
  type DayHours,
  formatPlainDateRange,
  groupWeek,
  gymClock,
  gymTimeZone,
  type HoursSource,
  specialLabel,
  specialOn,
  toHHmm,
  upcomingSpecials,
  weekdayOf,
} from "@/features/public-site/hours";

/**
 * The weekly opening hours (Saturday first, consecutive days with the same hours merged, e.g.
 * "Saturday – Thursday 06:00 – 23:00"), then the special-hours periods that haven't ended yet.
 * Today's row is highlighted once the page runs in the browser (in the gym's time zone).
 */
export function OpeningHours({ hours }: { hours: HoursSource }) {
  const t = useTranslations("Home.contact");
  const tDays = useTranslations("Home.days");
  const locale = useLocale();
  const now = useNow();

  const today = now ? gymClock(now, gymTimeZone(hours)).date : null;
  const todaySpecial = today ? specialOn(hours, today) : null;
  const todayWeekday = today && !todaySpecial ? weekdayOf(today) : null;

  const groups = groupWeek(hours);
  const specials = upcomingSpecials(hours, today);

  return (
    <div className="space-y-4">
      <ul className="space-y-1" aria-label={t("weeklyHours")}>
        {groups.map((group) => {
          const first = group.days[0];
          const last = group.days.at(-1)!;
          const label =
            group.days.length === 1
              ? tDays(first)
              : t("dayRange", { from: tDays(first), to: tDays(last) });
          const isToday = todayWeekday !== null && group.days.includes(todayWeekday);

          return (
            <HoursRow key={first} label={label} hours={group.hours} isToday={isToday} />
          );
        })}
      </ul>

      {specials.length > 0 && (
        <div className="space-y-2 border-t pt-4">
          <p className="flex items-center gap-2 text-sm font-medium">
            <CalendarClock className="size-4 text-primary" />
            {t("specialHours")}
          </p>
          <ul className="space-y-1">
            {specials.map((special) => {
              const range = formatPlainDateRange(special.startDate, special.endDate, locale);
              const name = specialLabel(special, locale);
              return (
                <HoursRow
                  key={special.startDate}
                  label={
                    <span className="flex flex-col">
                      {name && <bdi className="text-foreground">{name}</bdi>}
                      <span className={cn(name && "text-xs")}>{range}</span>
                    </span>
                  }
                  hours={
                    special.opensAt && special.closesAt
                      ? { opens: toHHmm(special.opensAt), closes: toHHmm(special.closesAt) }
                      : null
                  }
                  isToday={todaySpecial?.startDate === special.startDate}
                />
              );
            })}
          </ul>
        </div>
      )}
    </div>
  );
}

function HoursRow({
  label,
  hours,
  isToday,
}: {
  label: React.ReactNode;
  hours: DayHours;
  isToday: boolean;
}) {
  const t = useTranslations("Home.contact");
  return (
    <li
      className={cn(
        "flex items-center justify-between gap-4 rounded-lg px-3 py-2 text-sm",
        isToday ? "bg-primary/10 font-medium text-foreground" : "text-muted-foreground",
      )}
    >
      <span className="flex items-center gap-2">
        {label}
        {isToday && (
          <span className="shrink-0 rounded-full bg-primary px-2 py-0.5 text-xs text-primary-foreground">
            {t("today")}
          </span>
        )}
      </span>
      {hours ? (
        <span dir="ltr" className="shrink-0 tabular-nums">
          {hours.opens} – {hours.closes}
        </span>
      ) : (
        <span className="shrink-0">{t("closed")}</span>
      )}
    </li>
  );
}
