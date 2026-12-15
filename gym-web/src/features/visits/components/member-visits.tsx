"use client";

import { useState } from "react";
import {
  CalendarCheck2,
  CalendarDays,
  ChevronDown,
  ChevronUp,
  Clock,
  Flame,
  Info,
  ScanLine,
  type LucideIcon,
} from "lucide-react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { DataTablePagination } from "@/components/data-table/data-table-pagination";
import { EmptyState } from "@/components/shared/empty-state";
import { QueryError } from "@/components/shared/query-error";
import { CheckInResultBadge } from "@/features/check-ins/components/check-in-badges";
import type { VisitsOwner } from "@/features/visits/api";
import { useVisits } from "@/features/visits/queries";
import { useFormat } from "@/hooks/use-format";
import { cn } from "@/lib/utils";
import type { VisitItem, VisitsResponse } from "@/types";

const DEFAULT_PAGE_SIZE = 10;
/** How many visits the compact block on /me shows before "See all". */
const COMPACT_COUNT = 5;

// ------------------------------------------------------------------------------------------
// Building blocks
// ------------------------------------------------------------------------------------------

/** One small number tile. `info` adds an (i) with an explanation (hover title + screen readers). */
function StatTile({
  icon: Icon,
  label,
  value,
  hint,
  info,
}: {
  icon: LucideIcon;
  label: string;
  value: React.ReactNode;
  hint?: React.ReactNode;
  info?: string;
}) {
  return (
    <div className="rounded-lg border bg-card p-3" title={info}>
      <div className="flex items-center gap-2 text-sm text-muted-foreground">
        <span className="flex size-7 shrink-0 items-center justify-center rounded-md bg-primary/10 text-primary">
          <Icon className="size-4" />
        </span>
        {/* Wraps instead of truncating: on phones the tiles are narrow ("Visits this m…"). */}
        <span className="min-w-0 leading-tight font-medium">{label}</span>
        {info && (
          <span className="ms-auto shrink-0">
            <Info className="size-3.5" aria-hidden />
            <span className="sr-only">{info}</span>
          </span>
        )}
      </div>
      <p className="mt-2 text-2xl font-bold tracking-tight tabular-nums">{value}</p>
      {hint && <p className="mt-0.5 truncate text-xs text-muted-foreground">{hint}</p>}
    </div>
  );
}

/** This month, week streak, total and last visit. */
function VisitStats({ data, me }: { data: VisitsResponse; me: boolean }) {
  const t = useTranslations("Visits.stats");
  const f = useFormat();
  const streakInfo = me ? t("streakInfo") : t("streakInfoAdmin");

  return (
    <div className="space-y-2">
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <StatTile
          icon={CalendarDays}
          label={t("thisMonth")}
          value={f.number(data.visitsThisMonth)}
        />
        <StatTile
          icon={Flame}
          label={t("streak")}
          value={f.number(data.weekStreak)}
          hint={t("streakHint", { count: data.weekStreak })}
          info={streakInfo}
        />
        <StatTile icon={CalendarCheck2} label={t("total")} value={f.number(data.totalVisits)} />
        <StatTile
          icon={Clock}
          label={t("lastVisit")}
          value={
            data.lastVisitAt ? (
              <span className="text-base">{f.date(data.lastVisitAt)}</span>
            ) : (
              <span className="text-base text-muted-foreground">{t("never")}</span>
            )
          }
          hint={data.lastVisitAt ? f.time(data.lastVisitAt) : undefined}
        />
      </div>
      <p className="flex items-start gap-1.5 text-xs text-muted-foreground">
        <Info className="mt-0.5 size-3.5 shrink-0" aria-hidden />
        {streakInfo}
      </p>
    </div>
  );
}

/** The scans, newest first: day + time in gym time, Allowed / Denied and the reason. */
function VisitList({ items, label }: { items: VisitItem[]; label: string }) {
  const tReason = useTranslations("Enums.CheckInDenyReason");
  const f = useFormat();

  return (
    <ul className="divide-y" aria-label={label}>
      {items.map((visit) => (
        <li key={visit.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
          <div className="min-w-0">
            <p className="font-medium">{f.longDay(visit.checkedInAt)}</p>
            <p className="text-sm text-muted-foreground tabular-nums">
              {f.time(visit.checkedInAt)}
              {visit.result === "Denied" && visit.denyReason && (
                <>
                  {" · "}
                  <span className="text-destructive">{tReason(visit.denyReason)}</span>
                </>
              )}
            </p>
          </div>
          <CheckInResultBadge result={visit.result} />
        </li>
      ))}
    </ul>
  );
}

function VisitsSkeleton({ rows }: { rows: number }) {
  return (
    <div className="space-y-4">
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        {Array.from({ length: 4 }, (_, i) => (
          <Skeleton key={i} className="h-24 rounded-lg" />
        ))}
      </div>
      <div className="space-y-3">
        {Array.from({ length: rows }, (_, i) => (
          <Skeleton key={i} className="h-12 w-full" />
        ))}
      </div>
    </div>
  );
}

/** Stats + list + paging for one owner. `compact` = the /me block (last 5, then "See all"). */
function VisitsBody({ owner, compact }: { owner: VisitsOwner; compact: boolean }) {
  const t = useTranslations("Visits");
  const f = useFormat();
  const me = owner === "me";
  const [expanded, setExpanded] = useState(!compact);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE);
  const visits = useVisits(
    owner,
    expanded ? { page, pageSize } : { page: 1, pageSize: COMPACT_COUNT },
  );

  if (visits.isPending) return <VisitsSkeleton rows={compact ? 3 : 5} />;
  if (visits.isError) {
    return (
      <QueryError
        title={t("loadError")}
        error={visits.error}
        onRetry={() => void visits.refetch()}
        retrying={visits.isFetching}
      />
    );
  }

  const data = visits.data;
  const list = data.items;

  return (
    <div className="space-y-4">
      <VisitStats data={data} me={me} />

      {list.totalCount === 0 ? (
        <EmptyState
          icon={ScanLine}
          title={t("emptyTitle")}
          description={me ? t("memberEmpty") : t("adminEmpty")}
          className="py-8"
        />
      ) : (
        <div
          className={cn("transition-opacity", visits.isPlaceholderData && "opacity-50")}
          aria-busy={visits.isPlaceholderData}
        >
          <VisitList items={list.items} label={t("listLabel")} />
          {expanded && list.totalCount > (compact ? COMPACT_COUNT : 0) && (
            <div className="border-t pt-3">
              <DataTablePagination
                page={list.page}
                pageSize={list.pageSize}
                totalCount={list.totalCount}
                totalPages={list.totalPages}
                itemLabel={t("itemLabel")}
                onPageChange={setPage}
                onPageSizeChange={(size) => {
                  setPageSize(size);
                  setPage(1);
                }}
              />
            </div>
          )}
          {compact && list.totalCount > COMPACT_COUNT && (
            <div className="flex justify-center pt-2">
              <Button
                variant="ghost"
                size="sm"
                onClick={() => {
                  setExpanded((value) => !value);
                  setPage(1);
                }}
              >
                {expanded ? (
                  <>
                    <ChevronUp /> {t("showLess")}
                  </>
                ) : (
                  <>
                    <ChevronDown /> {t("seeAll", { total: f.number(list.totalCount) })}
                  </>
                )}
              </Button>
            </div>
          )}
        </div>
      )}
    </div>
  );
}

// ------------------------------------------------------------------------------------------
// Public components
// ------------------------------------------------------------------------------------------

/**
 * A member's visit history for the admin member page (GET /api/members/{id}/visits):
 * this month, week streak, total, last visit, and every scan (paged).
 */
export function MemberVisits({ memberId }: { memberId: number }) {
  const t = useTranslations("Visits");
  return (
    <Card>
      <CardHeader>
        <CardTitle>{t("title")}</CardTitle>
        <CardDescription>{t("description")}</CardDescription>
      </CardHeader>
      <CardContent>
        {/* key: another member starts again on page 1. */}
        <VisitsBody key={memberId} owner={{ memberId }} compact={false} />
      </CardContent>
    </Card>
  );
}

/** The logged-in member's visits on /me (GET /api/me/visits): stats + the last 5, "See all" pages through the rest. */
export function MyVisits() {
  const t = useTranslations("Visits");
  return (
    <Card>
      <CardHeader>
        <CardTitle>{t("myTitle")}</CardTitle>
        <CardDescription>{t("myDescription")}</CardDescription>
      </CardHeader>
      <CardContent>
        <VisitsBody owner="me" compact />
      </CardContent>
    </Card>
  );
}
