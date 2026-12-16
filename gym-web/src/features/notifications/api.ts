import { apiClient } from "@/lib/api-client";
import type { NotificationListParams, NotificationPage } from "@/features/notifications/types";

/** GET /api/notifications: newest first, with the current staff member's read state. */
export async function getNotifications(params: NotificationListParams): Promise<NotificationPage> {
  const response = await apiClient.get<NotificationPage>("/api/notifications", {
    params: {
      unreadOnly: params.unreadOnly ?? false,
      page: params.page ?? 1,
      pageSize: params.pageSize ?? 20,
    },
  });
  return response.data;
}

/** GET /api/notifications/unread-count: unread notifications of the last 30 days (the bell badge). */
export async function getUnreadCount(): Promise<number> {
  const response = await apiClient.get<{ count: number }>("/api/notifications/unread-count");
  return response.data.count;
}

/** POST /api/notifications/{id}/read */
export async function markNotificationRead(id: number): Promise<void> {
  await apiClient.post(`/api/notifications/${id}/read`);
}

/** POST /api/notifications/read-all */
export async function markAllNotificationsRead(): Promise<void> {
  await apiClient.post("/api/notifications/read-all");
}
