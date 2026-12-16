import {
  keepPreviousData,
  useMutation,
  useQuery,
  useQueryClient,
  type QueryClient,
  type QueryKey,
} from "@tanstack/react-query";
import { checkInKeys } from "@/features/check-ins/queries";
import { dashboardKeys } from "@/features/dashboard/queries";
import { memberKeys } from "@/features/members/queries";
import { membershipKeys } from "@/features/memberships/queries";
import {
  getNotifications,
  getUnreadCount,
  markAllNotificationsRead,
  markNotificationRead,
} from "@/features/notifications/api";
import type {
  NotificationListParams,
  NotificationPage,
  NotificationType,
} from "@/features/notifications/types";
import { paymentRequestKeys } from "@/features/payment-requests/queries";
import { paymentKeys } from "@/features/payments/queries";
import { sessionKeys } from "@/features/sessions/queries";

export const notificationKeys = {
  all: ["notifications"] as const,
  lists: () => [...notificationKeys.all, "list"] as const,
  list: (params: NotificationListParams) => [...notificationKeys.lists(), params] as const,
  unreadCount: () => [...notificationKeys.all, "unread-count"] as const,
};

/** The bell shows this many of the newest notifications. */
export const BELL_PAGE_SIZE = 10;

/**
 * The bell's badge. Live events refresh it at once (see NotificationsLive); the slow poll is only a
 * safety net for a dropped connection.
 */
export function useUnreadNotificationCount(enabled = true) {
  return useQuery({
    queryKey: notificationKeys.unreadCount(),
    queryFn: getUnreadCount,
    enabled,
    refetchInterval: 120_000,
  });
}

export function useNotifications(params: NotificationListParams, enabled = true) {
  return useQuery({
    queryKey: notificationKeys.list(params),
    queryFn: () => getNotifications(params),
    enabled,
    placeholderData: keepPreviousData,
  });
}

/** Marks the cached copies as read right away (the API call follows), so the dot disappears at once. */
function markCachedRead(queryClient: QueryClient, id: number | "all") {
  queryClient.setQueriesData<NotificationPage>({ queryKey: notificationKeys.lists() }, (page) =>
    page
      ? {
          ...page,
          items: page.items.map((n) => (id === "all" || n.id === id ? { ...n, read: true } : n)),
        }
      : page,
  );
  queryClient.setQueryData<number>(notificationKeys.unreadCount(), (count) =>
    count === undefined ? count : id === "all" ? 0 : Math.max(0, count - 1),
  );
}

export function useMarkNotificationRead() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: number) => markNotificationRead(id),
    onMutate: async (id) => {
      await queryClient.cancelQueries({ queryKey: notificationKeys.all });
      markCachedRead(queryClient, id);
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: notificationKeys.all }),
  });
}

export function useMarkAllNotificationsRead() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: markAllNotificationsRead,
    onMutate: async () => {
      await queryClient.cancelQueries({ queryKey: notificationKeys.all });
      markCachedRead(queryClient, "all");
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: notificationKeys.all }),
  });
}

/** The screens each kind of event changes (besides the bell itself). */
const KEYS_BY_TYPE: Record<NotificationType, readonly QueryKey[]> = {
  MemberRegistered: [memberKeys.all, dashboardKeys.all],
  PaymentRequestCreated: [paymentRequestKeys.all, dashboardKeys.all],
  PaymentRequestCancelled: [paymentRequestKeys.all, dashboardKeys.all],
  OnlinePaymentSucceeded: [
    paymentRequestKeys.all,
    paymentKeys.all,
    membershipKeys.all,
    memberKeys.all,
    dashboardKeys.all,
  ],
  OnlinePaymentFailed: [paymentRequestKeys.all, dashboardKeys.all],
  BookingCreated: [sessionKeys.all, memberKeys.all, dashboardKeys.all],
  BookingCancelled: [sessionKeys.all, memberKeys.all, dashboardKeys.all],
  MembershipExpiringToday: [membershipKeys.all, memberKeys.all, dashboardKeys.all],
};

/** A live notification arrived: refresh the bell and the screens it is about. */
export function refreshForNotification(queryClient: QueryClient, type: NotificationType) {
  return Promise.all(
    [notificationKeys.all, ...KEYS_BY_TYPE[type]].map((queryKey) =>
      queryClient.invalidateQueries({ queryKey }),
    ),
  );
}

/** A "refresh" signal (no notification of its own), e.g. "check-ins" after a scan at the desk. */
export function refreshForTopic(queryClient: QueryClient, topic: string) {
  if (topic === "check-ins") {
    return Promise.all([
      queryClient.invalidateQueries({ queryKey: checkInKeys.all }),
      queryClient.invalidateQueries({ queryKey: dashboardKeys.all }),
    ]);
  }
  return Promise.resolve();
}

/** Back after a dropped connection: anything may have happened meanwhile. */
export function refreshAfterReconnect(queryClient: QueryClient) {
  const keys: QueryKey[] = [
    notificationKeys.all,
    paymentRequestKeys.all,
    dashboardKeys.all,
    checkInKeys.all,
    memberKeys.lists(),
  ];
  return Promise.all(keys.map((queryKey) => queryClient.invalidateQueries({ queryKey })));
}
