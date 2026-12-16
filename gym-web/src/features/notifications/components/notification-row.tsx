"use client";

import { useTranslations } from "next-intl";
import {
  NOTIFICATION_ICON,
  useNotificationText,
  useRelativeTime,
} from "@/features/notifications/present";
import type { NotificationResponse } from "@/features/notifications/types";
import { useFormat } from "@/hooks/use-format";
import { cn } from "@/lib/utils";

/**
 * One notification: an icon per kind, the title and sentence in the page language, how long ago,
 * and a dot while unread. Used in the bell menu (compact) and on the notifications page.
 */
export function NotificationRow({
  notification: n,
  now,
  compact = false,
}: {
  notification: NotificationResponse;
  now: number;
  compact?: boolean;
}) {
  const t = useTranslations("Notifications");
  const f = useFormat();
  const describe = useNotificationText();
  const relative = useRelativeTime();
  const { title, body } = describe(n);
  const { icon: Icon, className } = NOTIFICATION_ICON[n.type];

  return (
    <div className="flex w-full min-w-0 items-start gap-3">
      <span
        className={cn(
          "mt-0.5 flex shrink-0 items-center justify-center rounded-full",
          compact ? "size-8" : "size-9",
          className,
        )}
      >
        <Icon className="size-4" />
      </span>
      <div className="min-w-0 flex-1 space-y-0.5">
        <p className={cn("text-sm", n.read ? "font-medium text-foreground/80" : "font-semibold")}>
          {title}
        </p>
        <p
          className={cn(
            "text-xs leading-relaxed whitespace-normal text-muted-foreground",
            compact && "line-clamp-3",
          )}
        >
          {body}
        </p>
        <time
          dateTime={n.createdAt}
          title={f.dateTime(n.createdAt)}
          className="block text-[0.6875rem] text-muted-foreground"
        >
          {relative(n.createdAt, now)}
        </time>
      </div>
      {!n.read && (
        <span
          className="mt-1.5 size-2 shrink-0 rounded-full bg-primary"
          role="img"
          aria-label={t("unread")}
        />
      )}
    </div>
  );
}
