import { apiClient } from "@/lib/api-client";
import type {
  BusinessRulesDto,
  GymSettingsResponse,
  UpdateGymSettingsRequest,
  UpdateOpeningHoursRequest,
} from "@/types";

/** GET /api/settings/gym (admin): everything the website shows, plus the business rules. */
export async function getGymSettings(): Promise<GymSettingsResponse> {
  const response = await apiClient.get<GymSettingsResponse>("/api/settings/gym");
  return response.data;
}

/**
 * PUT /api/settings/gym (admin): identity, contact, website texts and brand colour.
 * Empty optional fields are sent as null. 400 Validation.Failed on bad input.
 */
export async function updateGymSettings(
  body: UpdateGymSettingsRequest,
): Promise<GymSettingsResponse> {
  const response = await apiClient.put<GymSettingsResponse>("/api/settings/gym", body);
  return response.data;
}

/** PUT /api/settings/hours (admin): the 7 weekly rows and the special-hours periods. */
export async function updateOpeningHours(
  body: UpdateOpeningHoursRequest,
): Promise<GymSettingsResponse> {
  const response = await apiClient.put<GymSettingsResponse>("/api/settings/hours", body);
  return response.data;
}

/** PUT /api/settings/rules (admin): class limits, cancellation deadline and freeze limits. */
export async function updateBusinessRules(body: BusinessRulesDto): Promise<GymSettingsResponse> {
  const response = await apiClient.put<GymSettingsResponse>("/api/settings/rules", body);
  return response.data;
}
