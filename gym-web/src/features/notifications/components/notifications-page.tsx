"use client";

import { useState } from "react";
import { BellOff, CheckCheck, Loader2 } from "lucide-react";
import { useTranslations } from "next-intl";
import { DataTablePagination } from "@/components/data-table/data-table-pagination";
import { EmptyState } from "@/components/shared/empty-state";
import { PageHeader } from "@/components/shared/page-header";
import { QueryError } from "@/components/shared/query-error";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { useOpenNotification } from "@/features/notifications/components/notifications-live";
import { NotificationRow } from "@/features/notifications/components/notification-row";
import { useNow } from "@/features/notifications/present";
import {
  useMarkAllNotificationsRead,
  useNotifications,
  useUnreadNotificationCount,
} from "@/features/notifications/queries";

/** /dashboard/notifications: every staff notification, newest first, with paging and an unread filter. */
export function NotificationsPage() {
  const t = useTranslations("Notifications");
  const [unreadOnly, setUnreadOnly] = useState(false);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const list = useNotifications({ unreadOnly, page, pageSize });
  const unread = useUnreadNotificationCount();
  const markAll = useMarkAllNotificationsRead();
  const openNotification = useOpenNotification();
  const now = useNow();
  const items = list.data?.items ?? [];

  return (
    <div className="space-y-6">
      <PageHeader
        title={t("title")}
        description={t("pageDescription")}
        actions={
          <Button
            variant="outline"
            disabled={(unread.data ?? 0) === 0 || markAll.isPending}
            onClick={() => markAll.mutate()}
          >
            {markAll.isPending ? <Loader2 className="animate-spin" /> : <CheckCheck />}
            {t("markAllRead")}
          </Button>
        }
      />

      <Tabs
        value={unreadOnly ? "unread" : "all"}
        onValueChange={(value) => {
          setUnreadOnly(value === "unread");
          setPage(1);
        }}
      >
        <TabsList>
          <TabsTrigger value="all">{t("filterAll")}</TabsTrigger>
          <TabsTrigger value="unread">{t("filterUnread")}</TabsTrigger>
        </TabsList>
      </Tabs>

      <Card className="gap-0 overflow-hidden py-0">
        {list.isPending ? (
          <ul className="divide-y">
            {Array.from({ length: 6 }, (_, i) => (
              <li key={i} className="flex gap-3 p-4">
                <Skeleton className="size-9 shrink-0 rounded-full" />
                <div className="flex-1 space-y-2">
                  <Skeleton className="h-4 w-1/4" />
                  <Skeleton className="h-3 w-2/3" />
                </div>
              </li>
            ))}
          </ul>
        ) : list.isError ? (
          <div className="p-4">
            <QueryError
              title={t("loadError")}
              error={list.error}
              onRetry={() => list.refetch()}
              retrying={list.isFetching}
            />
          </div>
        ) : items.length === 0 ? (
          <EmptyState
            icon={BellOff}
            title={unreadOnly ? t("emptyUnread") : t("empty")}
            description={t("emptyHint")}
          />
        ) : (
          <ul className="divide-y" data-testid="notifications-list">
            {items.map((n) => (
              <li key={n.id}>
                <button
                  type="button"
                  data-testid="notification-item"
                  data-read={n.read ? "true" : "false"}
                  className="w-full p-4 text-start transition-colors hover:bg-muted/50 focus-visible:bg-muted/50 focus-visible:outline-none"
                  onClick={() => openNotification(n)}
                >
                  <NotificationRow notification={n} now={now} />
                </button>
              </li>
            ))}
          </ul>
        )}
      </Card>

      {list.data && (
        <DataTablePagination
          page={list.data.page}
          pageSize={list.data.pageSize}
          totalCount={list.data.totalCount}
          totalPages={list.data.totalPages ?? Math.ceil(list.data.totalCount / list.data.pageSize)}
          itemLabel={t("itemLabel")}
          onPageChange={setPage}
          onPageSizeChange={(size) => {
            setPageSize(size);
            setPage(1);
          }}
        />
      )}
    </div>
  );
}
