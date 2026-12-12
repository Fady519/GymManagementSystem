import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useRouter } from "next/navigation";
import { useStore } from "react-redux";
import { refreshPublicSite } from "@/features/settings/actions";
import {
  deleteBrandingImage,
  getGymSettings,
  updateBusinessRules,
  updateGymSettings,
  updateOpeningHours,
  uploadBrandingImage,
} from "@/features/settings/api";
import type { BrandingImageKind } from "@/features/settings/schemas";
import type { RootState } from "@/store/store";
import type {
  BusinessRulesDto,
  GymSettingsResponse,
  UpdateGymSettingsRequest,
  UpdateOpeningHoursRequest,
} from "@/types";

export const settingsKeys = {
  gym: ["settings", "gym"] as const,
};

export function useGymSettings() {
  return useQuery({ queryKey: settingsKeys.gym, queryFn: getGymSettings });
}

/**
 * Saves one part of the settings, then asks the Next.js server to refresh the cached website.
 * The result says whether the website already shows the change (live) or will within a minute.
 * Every settings endpoint answers with the full settings, so the query cache is simply replaced.
 */
function useSaveSettings<TBody>(save: (body: TBody) => Promise<GymSettingsResponse>) {
  const queryClient = useQueryClient();
  const store = useStore<RootState>();
  const router = useRouter();

  return useMutation({
    mutationFn: async (body: TBody) => {
      const saved = await save(body);
      // Read the token at this moment (it may have been refreshed while the form was open).
      const token = store.getState().auth.accessToken;
      const live = token ? await refreshPublicSite(token) : false;
      return { saved, live };
    },
    onSuccess: ({ saved, live }) => {
      queryClient.setQueryData(settingsKeys.gym, saved);
      // The app itself reads the same cached settings in the root layout (gym name, brand colour,
      // business rules used by the admin forms): re-render the server parts so they follow at once.
      if (live) router.refresh();
    },
  });
}

/** PUT /api/settings/gym: identity, contact, brand colour and website texts. */
export function useUpdateGymSettings() {
  return useSaveSettings((body: UpdateGymSettingsRequest) => updateGymSettings(body));
}

/** PUT /api/settings/hours: weekly opening hours and special hours. */
export function useUpdateOpeningHours() {
  return useSaveSettings((body: UpdateOpeningHoursRequest) => updateOpeningHours(body));
}

/** PUT /api/settings/rules: session, cancellation and freeze limits. */
export function useUpdateBusinessRules() {
  return useSaveSettings((body: BusinessRulesDto) => updateBusinessRules(body));
}

/** PUT /api/settings/logo | hero-image: uploads a new logo or hero image (multipart "file"). */
export function useUploadBrandingImage(kind: BrandingImageKind) {
  return useSaveSettings((file: File) => uploadBrandingImage(kind, file));
}

/** DELETE /api/settings/logo | hero-image: back to the built-in image. */
export function useDeleteBrandingImage(kind: BrandingImageKind) {
  return useSaveSettings<void>(() => deleteBrandingImage(kind));
}
