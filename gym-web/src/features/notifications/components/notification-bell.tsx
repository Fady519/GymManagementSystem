"use client";

import { useState, useSyncExternalStore } from "react";
import { Bell, BellOff, CheckCheck, Loader2 } from "lucide-react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { Skeleton } from "@/components/ui/skeleton";
import { Switch } from "@/components/ui/switch";
import { useFormat } from "@/hooks/use-format";
import { useOpenNotification } from "@/features/notifications/components/notifications-live";
import { NotificationRow } from "@/features/notifications/components/notification-row";
import { getHubStatus, subscribeHubStatus } from "@/features/notifications/hub";
import { useNotificationPrefs } from "@/features/notifications/prefs";
import { useNow } from "@/features/notifications/present";
import {
  BELL_PAGE_SIZE,
  useMarkAllNotificationsRead,
  useNotifications,
  useUnreadNotificationCount,
} from "@/features/notifications/queries";
import { Link } from "@/i18n/navigation";
import { playChime } from "@/lib/sound";

/**
 * The bell in the staff top bar: the unread count, and a menu with the newest notifications
 * (click = mark read + open the page), "Mark all as read", the sound / booking pop-up settings and
 * a link to the full list. Only rendered for Admin / Super admin (see AppShell).
 */
export function NotificationBell({ userId }: { userId: number }) {
  const t = useTranslations("Notifications");
  const f = useFormat();
  const [open, setOpen] = useState(false);
  const unread = useUnreadNotificationCount();
  const list = useNotifications({ page: 1, pageSize: BELL_PAGE_SIZE }, open);
  const markAll = useMarkAllNotificationsRead();
  const openNotification = useOpenNotification();
  const [prefs, setPrefs] = useNotificationPrefs(userId);
  const now = useNow();
  // The live connection's state, as data-live on the button (handy for tests and support).
  const live = useSyncExternalStore(subscribeHubStatus, getHubStatus, () => "idle" as const);

  const count = unread.data ?? 0;
  const items = list.data?.items ?? [];

  return (
    <DropdownMenu open={open} onOpenChange={setOpen}>
      <DropdownMenuTrigger asChild>
        <Button
          variant="ghost"
          size="icon-lg"
          className="relative"
          data-testid="notifications-bell"
          data-live={live}
          aria-label={count > 0 ? t("bellUnread", { count }) : t("bell")}
        >
          <Bell />
          {count > 0 && (
            <span
              data-testid="notifications-badge"
              className="absolute -end-0.5 -top-0.5 inline-flex h-5 min-w-5 items-center justify-center rounded-full bg-primary px-1 text-[0.6875rem] leading-none font-semibold text-primary-foreground tabular-nums ring-2 ring-background"
            >
              {count > 99 ? `${f.number(99)}+` : f.number(count)}
            </span>
          )}
        </Button>
      </DropdownMenuTrigger>

      <DropdownMenuContent
        align="end"
        className="w-[min(24rem,calc(100vw-1rem))] p-0"
        data-testid="notifications-menu"
      >
        <div className="flex items-center justify-between gap-2 px-3 py-2">
          <DropdownMenuLabel className="p-0 text-sm font-semibold text-foreground">
            {t("title")}
          </DropdownMenuLabel>
          <Button
            variant="ghost"
            size="sm"
            className="h-8 text-xs"
            disabled={count === 0 || markAll.isPending}
            onClick={() => markAll.mutate()}
          >
            {markAll.isPending ? <Loader2 className="animate-spin" /> : <CheckCheck />}
            {t("markAllRead")}
          </Button>
        </div>
        <DropdownMenuSeparator className="my-0" />

        <div className="max-h-[min(28rem,60svh)] overflow-y-auto p-1">
          {list.isPending ? (
            <div className="space-y-2 p-2" aria-busy="true">
              {Array.from({ length: 3 }, (_, i) => (
                <div key={i} className="flex gap-3">
                  <Skeleton className="size-8 shrink-0 rounded-full" />
                  <div className="flex-1 space-y-1.5">
                    <Skeleton className="h-3.5 w-1/3" />
                    <Skeleton className="h-3 w-5/6" />
                  </div>
                </div>
              ))}
            </div>
          ) : list.isError ? (
            <p className="px-3 py-6 text-center text-sm text-muted-foreground">{t("loadError")}</p>
          ) : items.length === 0 ? (
            <div className="flex flex-col items-center px-6 py-8 text-center">
              <div className="mb-3 flex size-10 items-center justify-center rounded-full bg-primary/10 text-primary">
                <BellOff className="size-5" />
              </div>
              <p className="text-sm font-semibold">{t("empty")}</p>
              <p className="mt-1 text-xs text-muted-foreground">{t("emptyHint")}</p>
            </div>
          ) : (
            items.map((n) => (
              <DropdownMenuItem
                key={n.id}
                className="items-start p-2"
                data-testid="notification-item"
                data-read={n.read ? "true" : "false"}
                onSelect={() => openNotification(n)}
              >
                <NotificationRow notification={n} now={now} compact />
              </DropdownMenuItem>
            ))
          )}
        </div>

        <DropdownMenuSeparator className="my-0" />
        <div className="p-1">
          <ToggleItem
            checked={prefs.sound}
            label={t("sound")}
            onChange={(checked) => {
              setPrefs({ sound: checked });
              // A preview (also unlocks audio: browsers only play sound after a click).
              if (checked) playChime();
            }}
          />
          <ToggleItem
            checked={prefs.bookingToasts}
            label={t("bookingToasts")}
            onChange={(checked) => setPrefs({ bookingToasts: checked })}
          />
        </div>
        <DropdownMenuSeparator className="my-0" />
        <div className="p-1">
          <DropdownMenuItem asChild className="justify-center font-medium text-primary">
            <Link href="/dashboard/notifications">{t("viewAll")}</Link>
          </DropdownMenuItem>
        </div>
      </DropdownMenuContent>
    </DropdownMenu>
  );
}

/** A setting in the menu: the whole row toggles it (keyboard too) and the menu stays open. */
function ToggleItem({
  checked,
  label,
  onChange,
}: {
  checked: boolean;
  label: string;
  onChange: (checked: boolean) => void;
}) {
  return (
    <DropdownMenuItem
      role="menuitemcheckbox"
      aria-checked={checked}
      className="justify-between gap-3"
      onSelect={(event) => {
        event.preventDefault();
        onChange(!checked);
      }}
    >
      {label}
      <Switch checked={checked} aria-hidden tabIndex={-1} className="pointer-events-none" />
    </DropdownMenuItem>
  );
}
