import { useMutation, useQuery, useQueryClient, type QueryClient } from "@tanstack/react-query";
import {
  deleteMyAccountPhoto,
  getMyAccount,
  updateMyAccount,
  uploadMyAccountPhoto,
} from "@/features/account/api";
import { memberPortalKeys } from "@/features/member-portal/queries";
import { trainerPortalKeys } from "@/features/trainer-portal/queries";
import { userUpdated } from "@/store/authSlice";
import { useAppDispatch } from "@/store/store";
import type { AccountProfileResponse, UpdateAccountProfileRequest } from "@/types";

export const accountKeys = {
  all: ["account"] as const,
  profile: () => [...accountKeys.all, "profile"] as const,
};

export function useMyAccount() {
  return useQuery({ queryKey: accountKeys.profile(), queryFn: getMyAccount });
}

/**
 * After a change: put the API's answer in the cache (the page updates at once), copy the name and
 * photo into the signed-in user (the header shows them), and refetch the member / trainer portal
 * profiles, which show the same name and photo.
 */
function useApplyProfile() {
  const queryClient = useQueryClient();
  const dispatch = useAppDispatch();
  return (profile: AccountProfileResponse) => {
    queryClient.setQueryData(accountKeys.profile(), profile);
    dispatch(userUpdated({ fullName: profile.fullName, photoUrl: profile.photoUrl }));
    return refreshPortalProfiles(queryClient);
  };
}

function refreshPortalProfiles(queryClient: QueryClient) {
  return Promise.all([
    queryClient.invalidateQueries({ queryKey: memberPortalKeys.profile() }),
    queryClient.invalidateQueries({ queryKey: trainerPortalKeys.profile() }),
  ]);
}

export function useUpdateMyAccount() {
  const apply = useApplyProfile();
  return useMutation({
    mutationFn: (body: UpdateAccountProfileRequest) => updateMyAccount(body),
    onSuccess: apply,
  });
}

export function useUploadMyAccountPhoto() {
  const apply = useApplyProfile();
  return useMutation({
    mutationFn: (file: File) => uploadMyAccountPhoto(file),
    onSuccess: apply,
  });
}

export function useDeleteMyAccountPhoto() {
  const queryClient = useQueryClient();
  const dispatch = useAppDispatch();
  return useMutation({
    mutationFn: deleteMyAccountPhoto,
    onSuccess: () => {
      queryClient.setQueryData<AccountProfileResponse>(accountKeys.profile(), (profile) =>
        profile ? { ...profile, photoUrl: null } : profile,
      );
      dispatch(userUpdated({ photoUrl: null }));
      return refreshPortalProfiles(queryClient);
    },
  });
}
