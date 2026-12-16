import { useTranslations } from "next-intl";
import { useFormat } from "@/hooks/use-format";
import { cn } from "@/lib/utils";

/**
 * "Starts on 23 Dec 2026" under the Upcoming badge of a membership that hasn't started yet.
 * `startsAt` is the UTC start from the API (shown as the gym-local day).
 */
export function StartsOnNote({ startsAt, className }: { startsAt: string; className?: string }) {
  const t = useTranslations("StartDate");
  const f = useFormat();
  return (
    <span data-testid="starts-on" className={cn("text-xs text-muted-foreground", className)}>
      {t("startsOn", { date: f.date(startsAt) })}
    </span>
  );
}
