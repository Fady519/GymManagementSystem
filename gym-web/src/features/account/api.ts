import { apiClient } from "@/lib/api-client";
import type { AccountProfileResponse, UpdateAccountProfileRequest } from "@/types";

// "My account" for every role. The user always comes from the access token (no id in the URL).
// The password is changed with changePassword in features/auth/api.ts.

/** GET /api/account: my name, email, roles, photo and (trainers) short bio. */
export async function getMyAccount(): Promise<AccountProfileResponse> {
  const response = await apiClient.get<AccountProfileResponse>("/api/account");
  return response.data;
}

/** PUT /api/account: my full name and, for trainers, the bio in English and Arabic. */
export async function updateMyAccount(
  body: UpdateAccountProfileRequest,
): Promise<AccountProfileResponse> {
  const response = await apiClient.put<AccountProfileResponse>("/api/account", body);
  return response.data;
}

/**
 * PUT /api/account/photo as multipart/form-data (field "photo"; JPG, PNG or WEBP, max 2 MB).
 * We don't set Content-Type: the browser adds it with the multipart boundary.
 */
export async function uploadMyAccountPhoto(file: File): Promise<AccountProfileResponse> {
  const form = new FormData();
  form.append("photo", file);
  const response = await apiClient.put<AccountProfileResponse>("/api/account/photo", form);
  return response.data;
}

/** DELETE /api/account/photo (204). */
export async function deleteMyAccountPhoto(): Promise<void> {
  await apiClient.delete("/api/account/photo");
}
