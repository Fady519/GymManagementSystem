/**
 * Staff notifications (GET /api/notifications and the SignalR hub /hubs/notifications).
 * Written by hand (the shapes are small and the hub messages are not in the OpenAPI document).
 */

export const NOTIFICATION_TYPES = [
  "MemberRegistered",
  "PaymentRequestCreated",
  "OnlinePaymentSucceeded",
  "OnlinePaymentFailed",
  "PaymentRequestCancelled",
  "BookingCreated",
  "BookingCancelled",
  "MembershipExpiringToday",
] as const;

export type NotificationType = (typeof NOTIFICATION_TYPES)[number];

export function isNotificationType(value: unknown): value is NotificationType {
  return typeof value === "string" && (NOTIFICATION_TYPES as readonly string[]).includes(value);
}

/** Booking events are frequent and low priority: listed in the bell, but no toast by default. */
export const LOW_PRIORITY_TYPES: readonly NotificationType[] = ["BookingCreated", "BookingCancelled"];

/**
 * The details as text values. Keys per type:
 * - MemberRegistered: memberId, memberName
 * - PaymentRequestCreated / PaymentRequestCancelled / OnlinePaymentSucceeded / OnlinePaymentFailed:
 *   requestId, memberName, planName, planNameAr, amount ("450.00"), method (PaymentMethod),
 *   reason (OnlinePaymentFailed only: "Declined" | "AmountMismatch" | "MembershipRunning")
 * - BookingCreated / BookingCancelled: sessionId, memberName, category, categoryAr, start (UTC ISO)
 * - MembershipExpiringToday: membershipId, memberId, memberName, planName, planNameAr, end (UTC ISO)
 */
export type NotificationPayload = Record<string, string | null | undefined>;

/** One notification as the hub pushes it ("notification" message). */
export type LiveNotification = {
  id: number;
  type: NotificationType;
  payload: NotificationPayload;
  /** A relative app path (e.g. /dashboard/payment-requests), or null. */
  link: string | null;
  /** UTC ISO date. */
  createdAt: string;
};

/** One notification from the REST API, with the current staff member's read state. */
export type NotificationResponse = LiveNotification & { read: boolean };

export type NotificationPage = {
  items: NotificationResponse[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages?: number;
};

export type NotificationListParams = {
  unreadOnly?: boolean;
  page?: number;
  pageSize?: number;
};

/** "refresh" message: something changed that has no notification of its own (e.g. a desk scan). */
export type RefreshSignal = { topic: string };
