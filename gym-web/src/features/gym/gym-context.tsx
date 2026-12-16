"use client";

import { createContext, useContext } from "react";
import { useTranslations } from "next-intl";
import type { BusinessRulesDto, GymSettingsResponse } from "@/types";

/**
 * The gym's public settings (name, contact, hours, marketing texts, brand colour and business rules),
 * loaded once on the server by the root layout (cached, refreshed about once a minute and right after
 * an admin saves the settings) and shared with every client component through this context.
 *
 * Server components don't need it: they get the same object from getGymSettings() as a prop.
 */
const GymContext = createContext<GymSettingsResponse | null>(null);

export function GymProvider({
  gym,
  children,
}: {
  gym: GymSettingsResponse | null;
  children: React.ReactNode;
}) {
  return <GymContext.Provider value={gym}>{children}</GymContext.Provider>;
}

/**
 * The same values as GymSettings in the API database before anyone edits them (they were the
 * appsettings defaults). Only used while the settings can't be loaded; the API always enforces
 * the real values.
 */
export const DEFAULT_RULES: BusinessRulesDto = {
  maxSessionCapacity: 25,
  minSessionMinutes: 30,
  maxSessionMinutes: 240,
  cancellationDeadlineHours: 2,
  minFreezeDays: 3,
  maxFreezeDays: 30,
  maxTotalFreezeDays: 30,
  expiryReminderDays: 3,
  maxStartDelayDays: 30,
};

/** The full public settings, or null when the API couldn't be reached. */
export function useGym(): GymSettingsResponse | null {
  return useContext(GymContext);
}

/** The gym's name from the settings (falls back to a neutral word when the API is unreachable). */
export function useGymName(): string {
  const gym = useContext(GymContext);
  const t = useTranslations("Common");
  return gym?.gymName ?? t("brand");
}

/** The business rules from the settings (session limits, cancellation deadline, freeze limits). */
export function useGymRules(): BusinessRulesDto {
  return useContext(GymContext)?.rules ?? DEFAULT_RULES;
}
