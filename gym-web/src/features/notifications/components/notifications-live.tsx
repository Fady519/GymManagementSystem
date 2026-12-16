"use client";

import { useCallback, useEffect, useRef } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { startStaffHub } from "@/features/notifications/hub";
import { readNotificationPrefs } from "@/features/notifications/prefs";
import { safeNotificationLink, useNotificationText } from "@/features/notifications/present";
import {
  refreshAfterReconnect,
  refreshForNotification,
  refreshForTopic,
  useMarkNotificationRead,
} from "@/features/notifications/queries";
import {
  LOW_PRIORITY_TYPES,
  type LiveNotification,
  type NotificationType,
} from "@/features/notifications/types";

const ACTION_TYPES: readonly NotificationType[] = ["PaymentRequestCreated", "OnlinePaymentFailed"];
import { useRouter } from "@/i18n/navigation";
import { playChime } from "@/lib/sound";

/** Opening a notification: mark it read (if needed) and go to the page it is about. */
export function useOpenNotification() {
  const router = useRouter();
  const { mutate: markRead } = useMarkNotificationRead();
  return useCallback(
    (n: { id: number; link: string | null; read?: boolean }) => {
      if (!n.read) markRead(n.id);
      const link = safeNotificationLink(n.link);
      // next-intl's router adds the current language prefix (/ar/...).
      if (link) router.push(link);
    },
    [markRead, router],
  );
}

/**
 * Keeps the staff app live while it is open: holds the SignalR connection for `userId` (an Admin or
 * Super admin; the app shell never renders this for anyone else) and, for every event,
 *   - refreshes the bell and the screens it is about (payment requests + the sidebar badge, members,
 *     dashboard, payments, memberships, sessions, check-ins);
 *   - shows a toast with an "Open" button (booking events only when turned on in the bell);
 *   - plays a short chime when the user turned sound on.
 * Unmounting (sign-out, account switch, leaving the staff area) stops the connection.
 */
export function NotificationsLive({ userId }: { userId: number }) {
  const t = useTranslations("Notifications");
  const queryClient = useQueryClient();
  const describe = useNotificationText();
  const openNotification = useOpenNotification();

  // The hub handlers are created once per user; they read the latest helpers from here.
  const latest = useRef({ t, describe, openNotification });
  useEffect(() => {
    latest.current = { t, describe, openNotification };
  });

  useEffect(() => {
    const onNotification = (n: LiveNotification) => {
      void refreshForNotification(queryClient, n.type);
      const prefs = readNotificationPrefs(userId);
      const lowPriority = LOW_PRIORITY_TYPES.includes(n.type);
      if (lowPriority && !prefs.bookingToasts) return;

      const { t: tr, describe: text, openNotification: open } = latest.current;
      const { title, body } = text(n);
      const show = n.type === "OnlinePaymentFailed" ? toast.warning : toast.info;
      show(title, {
        id: `notification-${n.id}`,
        description: body,
        // Things waiting for staff (a transfer to review, a failed online payment) stay up longer.
        duration: ACTION_TYPES.includes(n.type) ? 15_000 : 8_000,
        action: safeNotificationLink(n.link)
          ? { label: tr("view"), onClick: () => open({ ...n, read: false }) }
          : undefined,
      });
      if (prefs.sound) playChime();
    };

    return startStaffHub(userId, {
      onNotification,
      onRefresh: ({ topic }) => void refreshForTopic(queryClient, topic),
      onReconnected: () => void refreshAfterReconnect(queryClient),
    });
  }, [userId, queryClient]);

  return null;
}
