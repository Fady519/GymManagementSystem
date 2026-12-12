import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { checkInKeys } from "@/features/check-ins/queries";
import { getVisits, type VisitsOwner, type VisitsParams } from "@/features/visits/api";

/**
 * Visits live under the check-ins keys, so a scan at the desk (which refreshes checkInKeys.all)
 * also refreshes the member's visit history and streak.
 */
export const visitKeys = {
  all: [...checkInKeys.all, "visits"] as const,
  list: (owner: VisitsOwner, params: VisitsParams) =>
    [...visitKeys.all, owner === "me" ? "me" : owner.memberId, params] as const,
};

/** One page of a member's visits with the stats. The previous page stays visible while the next loads. */
export function useVisits(owner: VisitsOwner, params: VisitsParams) {
  return useQuery({
    queryKey: visitKeys.list(owner, params),
    queryFn: () => getVisits(owner, params),
    placeholderData: keepPreviousData,
  });
}
