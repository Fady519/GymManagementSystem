import { apiClient } from "@/lib/api-client";
import type { BrandingImageKind } from "@/features/settings/schemas";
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

const IMAGE_PATHS: Record<BrandingImageKind, string> = {
  logo: "/api/settings/logo",
  hero: "/api/settings/hero-image",
};

/**
 * PUT /api/settings/logo | /api/settings/hero-image (admin) as multipart/form-data, field "file"
 * (JPG, PNG or WEBP, max 2 MB). We don't set Content-Type: the browser adds it with the boundary.
 */
export async function uploadBrandingImage(
  kind: BrandingImageKind,
  file: File,
): Promise<GymSettingsResponse> {
  const form = new FormData();
  form.append("file", file);
  const response = await apiClient.put<GymSettingsResponse>(IMAGE_PATHS[kind], form);
  return response.data;
}

/** DELETE /api/settings/logo | /api/settings/hero-image (admin): back to the built-in image. */
export async function deleteBrandingImage(kind: BrandingImageKind): Promise<GymSettingsResponse> {
  const response = await apiClient.delete<GymSettingsResponse>(IMAGE_PATHS[kind]);
  return response.data;
}
