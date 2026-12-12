import { useMemo } from "react";
import { useTimeZone } from "next-intl";
import { gymTime, type GymTime } from "@/lib/gym-time";
import { resolveTimeZone } from "@/lib/time-zone";

/**
 * The gym's IANA time zone (GymSettingsResponse.timeZoneId), e.g. "Africa/Cairo".
 *
 * It travels with next-intl: i18n/request.ts sets `timeZone` from the cached gym settings for each
 * request, and NextIntlClientProvider (root layout) hands the same value to the browser. Reading it
 * through next-intl (instead of GymProvider's React context) means it also works in non-async server
 * components, like useFormat(). Both come from the same getGymSettings() call, so they always agree.
 */
export function useGymTimeZone(): string {
  return resolveTimeZone(useTimeZone());
}

/**
 * Gym time <-> UTC helpers in the gym's time zone (see lib/gym-time.ts):
 *
 *   const gt = useGymTime();
 *   gt.toUtc("2026-10-10", "19:00")   // "2026-10-10T16:00:00.000Z" (Cairo, summer time)
 *   gt.today()                        // "2026-10-10"
 */
export function useGymTime(): GymTime {
  const timeZone = useGymTimeZone();
  return useMemo(() => gymTime(timeZone), [timeZone]);
}
