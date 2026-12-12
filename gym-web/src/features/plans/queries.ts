import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useStore } from "react-redux";
import { createPlan, deletePlan, getPlans, setPlanStatus, updatePlan } from "@/features/plans/api";
import { refreshPublicSite } from "@/features/settings/actions";
import type { RootState } from "@/store/store";
import type { CreatePlanRequest } from "@/types";

/**
 * Query keys in one place. Every mutation below invalidates planKeys.all,
 * which refreshes every plans query on the screen (admin table and public pricing).
 */
export const planKeys = {
  all: ["plans"] as const,
  list: (isActive?: boolean) => [...planKeys.all, "list", { isActive }] as const,
};

/** The plans list, cached and shared by every component that asks for the same filter. */
export function usePlans(isActive?: boolean) {
  return useQuery({
    queryKey: planKeys.list(isActive),
    queryFn: () => getPlans(isActive),
  });
}

/**
 * After a plan change: refresh the plans queries on screen and ask the Next.js server to refresh
 * the cached public pricing section (best effort; otherwise the website follows within a minute).
 */
function useAfterPlanChange() {
  const queryClient = useQueryClient();
  const store = useStore<RootState>();
  return () => {
    const token = store.getState().auth.accessToken;
    if (token) void refreshPublicSite(token);
    return queryClient.invalidateQueries({ queryKey: planKeys.all });
  };
}

/** Create (id = null) or update a plan. */
export function useSavePlan() {
  const afterChange = useAfterPlanChange();
  return useMutation({
    mutationFn: ({ id, body }: { id: number | null; body: CreatePlanRequest }) =>
      id === null ? createPlan(body) : updatePlan(id, body),
    onSuccess: afterChange,
  });
}

export function useSetPlanStatus() {
  const afterChange = useAfterPlanChange();
  return useMutation({
    mutationFn: ({ id, isActive }: { id: number; isActive: boolean }) =>
      setPlanStatus(id, isActive),
    onSuccess: afterChange,
  });
}

export function useDeletePlan() {
  const afterChange = useAfterPlanChange();
  return useMutation({
    mutationFn: (id: number) => deletePlan(id),
    onSuccess: afterChange,
  });
}
