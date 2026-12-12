/**
 * The gym's time zone. Every date/time shown to users, and every local date/time typed into a form,
 * is in this zone (the API stores UTC), whatever the visitor's device says.
 *
 * The real value is the IANA id in the gym settings (GymSettingsResponse.timeZoneId, GET /api/public/gym):
 *   - server: i18n/request.ts gives it to next-intl as `timeZone` (from the cached getGymSettings());
 *   - browser: NextIntlClientProvider passes that same `timeZone` down, read with useGymTimeZone().
 * DEFAULT_TIME_ZONE is only the fallback while the settings can't be loaded.
 */
export const DEFAULT_TIME_ZONE = "Africa/Cairo";

/** A time zone id that Intl accepts: the given one when valid, otherwise DEFAULT_TIME_ZONE. */
export function resolveTimeZone(id: string | null | undefined): string {
  if (id) {
    try {
      new Intl.DateTimeFormat("en-GB", { timeZone: id });
      return id;
    } catch {
      // An id this browser/runtime doesn't know: Intl would throw on every format call.
    }
  }
  return DEFAULT_TIME_ZONE;
}
