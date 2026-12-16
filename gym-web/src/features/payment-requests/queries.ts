import { useSyncExternalStore } from "react";
import {
  keepPreviousData,
  useMutation,
  useQuery,
  useQueryClient,
  type QueryClient,
} from "@tanstack/react-query";
import { dashboardKeys } from "@/features/dashboard/queries";
import { memberPortalKeys } from "@/features/member-portal/queries";
import { memberKeys } from "@/features/members/queries";
import { membershipKeys } from "@/features/memberships/queries";
import { getHubStatus, subscribeHubStatus } from "@/features/notifications/hub";
import {
  approvePaymentRequest,
  cancelMyPaymentRequest,
  completeFakePayment,
  createMyPaymentRequest,
  getMyPaymentOptions,
  getMyPaymentRequests,
  getPaymentRequestCounts,
  getPaymentRequests,
  rejectPaymentRequest,
  startOnlinePayment,
  type NewPaymentRequest,
  type PaymentRequestListParams,
} from "@/features/payment-requests/api";
import { paymentKeys } from "@/features/payments/queries";
import type { PaymentRequestResponse } from "@/features/payment-requests/types";

// ---------------------------------------------------------------------------------------------
// Member
// ---------------------------------------------------------------------------------------------

// Under the member-portal key, so invalidating memberPortalKeys.all also refreshes these.
export const myPaymentRequestKeys = {
  all: [...memberPortalKeys.all, "payment-requests"] as const,
  options: () => [...myPaymentRequestKeys.all, "options"] as const,
  list: () => [...myPaymentRequestKeys.all, "list"] as const,
};

export function useMyPaymentOptions() {
  return useQuery({ queryKey: myPaymentRequestKeys.options(), queryFn: getMyPaymentOptions });
}

export function useMyPaymentRequests() {
  return useQuery({ queryKey: myPaymentRequestKeys.list(), queryFn: getMyPaymentRequests });
}

/**
 * Sending, cancelling or completing a payment changes the open request, the list and (once
 * approved) the member's memberships and payments, so the whole member portal is refreshed.
 */
function useRefreshMemberPortal() {
  const queryClient = useQueryClient();
  return () => queryClient.invalidateQueries({ queryKey: memberPortalKeys.all });
}

export function useCreateMyPaymentRequest() {
  const refresh = useRefreshMemberPortal();
  return useMutation({
    mutationFn: (body: NewPaymentRequest) => createMyPaymentRequest(body),
    onSuccess: refresh,
  });
}

export function useStartOnlinePayment() {
  return useMutation({
    mutationFn: ({
      planId,
      startDate,
      lang,
    }: {
      planId: number;
      startDate: string | null;
      lang: "en" | "ar";
    }) => startOnlinePayment(planId, startDate, lang),
  });
}

export function useCancelMyPaymentRequest() {
  const refresh = useRefreshMemberPortal();
  // Refreshed on failure too: the request may have been reviewed in the meantime.
  return useMutation({ mutationFn: cancelMyPaymentRequest, onSettled: refresh });
}

export function useCompleteFakePayment() {
  const refresh = useRefreshMemberPortal();
  return useMutation({
    mutationFn: ({ reference, success }: { reference: string; success: boolean }) =>
      completeFakePayment(reference, success),
    onSettled: refresh,
  });
}

// ---------------------------------------------------------------------------------------------
// Staff inbox
// ---------------------------------------------------------------------------------------------

export const paymentRequestKeys = {
  all: ["payment-requests"] as const,
  lists: () => [...paymentRequestKeys.all, "list"] as const,
  list: (params: PaymentRequestListParams) => [...paymentRequestKeys.lists(), params] as const,
  counts: () => [...paymentRequestKeys.all, "counts"] as const,
};

export function usePaymentRequests(params: PaymentRequestListParams) {
  return useQuery({
    queryKey: paymentRequestKeys.list(params),
    queryFn: () => getPaymentRequests(params),
    placeholderData: keepPreviousData,
  });
}

/**
 * The numbers on the sidebar badge and the inbox tabs. Staff get live updates (the notifications hub
 * refreshes them on every payment event), so polling is only the safety net: every 5 minutes while
 * the live connection is up, every minute when it isn't.
 */
export function usePaymentRequestCounts(enabled = true) {
  const live = useSyncExternalStore(
    subscribeHubStatus,
    () => getHubStatus() === "connected",
    () => false,
  );
  return useQuery({
    queryKey: paymentRequestKeys.counts(),
    queryFn: getPaymentRequestCounts,
    enabled,
    refetchInterval: live ? 300_000 : 60_000,
  });
}

/**
 * A review creates (approve) or doesn't create (reject) a membership and a payment, so the inbox,
 * the counts and every screen that shows memberships, payments or the member are refreshed.
 */
function refreshAfterReview(queryClient: QueryClient, changed?: PaymentRequestResponse) {
  return Promise.all([
    queryClient.invalidateQueries({ queryKey: paymentRequestKeys.all }),
    queryClient.invalidateQueries({ queryKey: paymentKeys.all }),
    queryClient.invalidateQueries({ queryKey: membershipKeys.all }),
    queryClient.invalidateQueries({ queryKey: memberKeys.lists() }),
    queryClient.invalidateQueries({ queryKey: dashboardKeys.all }),
    ...(changed
      ? [queryClient.invalidateQueries({ queryKey: memberKeys.detail(changed.memberId) })]
      : []),
  ]);
}

export function useApprovePaymentRequest() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ id, note }: { id: number; note: string | null }) =>
      approvePaymentRequest(id, note),
    // Refreshed on failure too: a 409 means someone else already reviewed it.
    onSettled: (changed) => refreshAfterReview(queryClient, changed),
  });
}

export function useRejectPaymentRequest() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ id, reason }: { id: number; reason: string }) =>
      rejectPaymentRequest(id, reason),
    onSettled: (changed) => refreshAfterReview(queryClient, changed),
  });
}
