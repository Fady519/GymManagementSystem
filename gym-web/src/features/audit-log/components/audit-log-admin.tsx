"use client";

import { useCallback, useMemo } from "react";
import { Eye, ScrollText, SearchX, ShieldAlert } from "lucide-react";
import { useTranslations } from "next-intl";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { DataTable, createColumns } from "@/components/data-table/data-table";
import { DataTablePagination } from "@/components/data-table/data-table-pagination";
import { SearchInput } from "@/components/data-table/search-input";
import { EmptyState } from "@/components/shared/empty-state";
import { ExportButton } from "@/components/shared/export-button";
import { PageHeader } from "@/components/shared/page-header";
import { QueryError } from "@/components/shared/query-error";
import type { AuditLogFilters } from "@/features/audit-log/api";
import { AuditLogDetailsSheet } from "@/features/audit-log/components/audit-log-details-sheet";
import { actionTone, useAuditLabels } from "@/features/audit-log/labels";
import { useAuditLogFilters, useAuditLogs } from "@/features/audit-log/queries";
import { useAuth } from "@/features/auth/hooks";
import { useDialogState } from "@/hooks/use-dialog-state";
import { useFormat } from "@/hooks/use-format";
import { useGymTime } from "@/hooks/use-gym-time";
import { pageSizeFrom, useClampPage, useListParams } from "@/hooks/use-list-params";
import { isolate } from "@/lib/bidi";
import { addDays, isPlainDate } from "@/lib/gym-time";
import { roleKey } from "@/lib/roles";
import { cn } from "@/lib/utils";
import type { AuditLogResponse } from "@/types";

const col = createColumns<AuditLogResponse>();
const DEFAULT_PAGE_SIZE = 20;

/** The period choices; labels under AuditLog.ranges.<value>. */
const RANGES = ["today", "7d", "30d", "all", "custom"] as const;
type Range = (typeof RANGES)[number];

/** A period -> gym-local days [from, to) (`to` exclusive); turned into UTC moments for the API. */
function rangeToDays(range: Range, customFrom: string, customTo: string, today: string) {
  switch (range) {
    case "today":
      return { from: today, to: addDays(today, 1) };
    case "7d":
      return { from: addDays(today, -6), to: addDays(today, 1) };
    case "30d":
      return { from: addDays(today, -29), to: addDays(today, 1) };
    case "custom":
      return {
        from: isPlainDate(customFrom) ? customFrom : null,
        to: isPlainDate(customTo) ? addDays(customTo, 1) : null,
      };
    default:
      return { from: null, to: null };
  }
}

/**
 * /dashboard/audit-log (Super admin only): who did what sensitive thing and when — refunds,
 * cancellations, price and settings changes, accounts disabled, temporary passwords, payment
 * approvals... Filters live in the URL; a row opens the old → new values.
 */
export function AuditLogAdmin() {
  const t = useTranslations("AuditLog");
  const f = useFormat();
  const gt = useGymTime();
  const labels = useAuditLabels();
  const { user: me } = useAuth();
  const isSuperAdmin = me ? roleKey(me.roles) === "superAdmin" : false;

  const params = useListParams();
  const rawRange = params.string("range", "30d");
  const range: Range = (RANGES as readonly string[]).includes(rawRange) ? (rawRange as Range) : "30d";
  const customFrom = params.string("from");
  const customTo = params.string("to");
  const action = params.string("action") || null;
  const entityType = params.string("entityType") || null;
  const entityId = params.string("entityId") || null;
  const actor = params.string("actor");
  const search = params.string("search");
  const page = params.number("page", 1);
  const pageSize = pageSizeFrom(params, DEFAULT_PAGE_SIZE);

  const days = rangeToDays(range, customFrom, customTo, gt.today());
  const badCustomRange =
    range === "custom" && days.from !== null && days.to !== null && days.to <= days.from;
  const filters: AuditLogFilters = {
    from: days.from ? gt.toUtc(days.from) : null,
    to: days.to && !badCustomRange ? gt.toUtc(days.to) : null,
    action,
    entityType,
    entityId,
    actor,
    search,
  };

  const options = useAuditLogFilters(isSuperAdmin);
  const logs = useAuditLogs({ ...filters, page, pageSize }, isSuperAdmin);
  const { set: setParams } = params;
  const setPage = useCallback((next: number) => setParams({ page: next }), [setParams]);
  useClampPage(logs.data, page, setPage);

  const details = useDialogState<AuditLogResponse>();
  const { show: showDetails } = details;

  const columns = useMemo(
    () =>
      col.columns([
        col.accessor("createdAt", {
          header: t("columns.time"),
          meta: { card: "field" },
          cell: ({ getValue }) => (
            <div className="whitespace-nowrap">
              <p>{f.date(getValue())}</p>
              <p className="text-xs text-muted-foreground tabular-nums">{f.time(getValue())}</p>
            </div>
          ),
        }),
        col.accessor("action", {
          header: t("columns.action"),
          meta: { card: "title" },
          cell: ({ row }) => (
            <div className="min-w-0 space-y-1">
              <Badge variant="outline" className={cn(actionTone(row.original.action))}>
                {labels.action(row.original.action)}
              </Badge>
              <p className="max-w-md truncate text-xs text-muted-foreground" dir="auto">
                <bdi>{row.original.summary}</bdi>
              </p>
            </div>
          ),
        }),
        col.accessor("actorName", {
          header: t("columns.actor"),
          meta: { card: "field" },
          cell: ({ row }) => (
            <div className="min-w-0">
              <p className="truncate font-medium">
                <bdi>{row.original.actorUserId ? row.original.actorName : t("system")}</bdi>
              </p>
              {row.original.actorEmail && (
                <p className="truncate text-xs text-muted-foreground">
                  <bdi dir="ltr">{row.original.actorEmail}</bdi>
                </p>
              )}
            </div>
          ),
        }),
        col.accessor("entityType", {
          header: t("columns.record"),
          meta: { card: "field", className: "hidden md:table-cell" },
          cell: ({ row }) => (
            <span className="whitespace-nowrap">
              {labels.entity(row.original.entityType)}
              {row.original.entityId && (
                <bdi dir="ltr" className="ms-1 text-muted-foreground">
                  #{row.original.entityId}
                </bdi>
              )}
            </span>
          ),
        }),
        col.display({
          id: "actions",
          header: () => <span className="sr-only">{t("columns.details")}</span>,
          meta: { className: "w-12 text-end", card: "actions" },
          cell: ({ row }) => (
            <Button
              variant="ghost"
              size="icon"
              onClick={() => showDetails(row.original)}
              aria-label={t("openDetails", {
                action: labels.action(row.original.action),
                date: f.dateTime(row.original.createdAt),
              })}
              title={t("columns.details")}
            >
              <Eye />
            </Button>
          ),
        }),
      ]),
    [t, f, labels, showDetails],
  );

  // AppShell already sends a normal Admin back to /dashboard; this is only a safety net.
  if (me && !isSuperAdmin) {
    return (
      <EmptyState
        icon={ShieldAlert}
        title={t("forbidden.title")}
        description={t("forbidden.description")}
      />
    );
  }

  const data = logs.data;
  const filtered = range !== "30d" || Boolean(action || entityType || entityId || actor || search);
  const reset = () =>
    params.set({
      range: null,
      from: null,
      to: null,
      action: null,
      entityType: null,
      entityId: null,
      actor: null,
      search: null,
    });

  return (
    <div data-testid="audit-log" className="space-y-6">
      <PageHeader
        title={t("title")}
        description={data ? t("count", { count: data.totalCount }) : t("description")}
        actions={
          <ExportButton
            name="audit-log"
            itemLabel={t("itemLabel")}
            filters={filters}
            disabled={badCustomRange || data?.totalCount === 0}
          />
        }
      />

      <div className="flex flex-col gap-3 lg:flex-row lg:flex-wrap lg:items-center">
        <Select
          value={range}
          onValueChange={(value) => params.set({ range: value === "30d" ? null : value })}
        >
          <SelectTrigger className="w-full lg:w-44" aria-label={t("filters.period")}>
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {RANGES.map((r) => (
              <SelectItem key={r} value={r}>
                {t(`ranges.${r}`)}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        {range === "custom" && (
          <div className="flex items-center gap-2">
            <Input
              type="date"
              aria-label={t("filters.from")}
              value={customFrom}
              max={customTo || undefined}
              onChange={(event) => params.set({ from: event.target.value || null })}
              className="min-w-0 flex-1 lg:w-40 lg:flex-none"
            />
            <span className="text-sm text-muted-foreground">{t("filters.to")}</span>
            <Input
              type="date"
              aria-label={t("filters.toLabel")}
              value={customTo}
              min={customFrom || undefined}
              onChange={(event) => params.set({ to: event.target.value || null })}
              className="min-w-0 flex-1 lg:w-40 lg:flex-none"
            />
          </div>
        )}
        <Select
          value={action ?? "all"}
          onValueChange={(value) => params.set({ action: value === "all" ? null : value })}
        >
          <SelectTrigger className="w-full lg:w-56" aria-label={t("filters.action")}>
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">{t("filters.allActions")}</SelectItem>
            {(options.data?.actions ?? []).map((value) => (
              <SelectItem key={value} value={value}>
                {labels.action(value)}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        <Select
          value={entityType ?? "all"}
          onValueChange={(value) =>
            params.set({ entityType: value === "all" ? null : value, entityId: null })
          }
        >
          <SelectTrigger className="w-full lg:w-44" aria-label={t("filters.record")}>
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">{t("filters.allRecords")}</SelectItem>
            {(options.data?.entityTypes ?? []).map((value) => (
              <SelectItem key={value} value={value}>
                {labels.entity(value)}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        <SearchInput
          value={actor}
          onChange={(value) => params.set({ actor: value })}
          placeholder={t("filters.actor")}
          className="lg:w-56"
        />
        <SearchInput
          value={search}
          onChange={(value) => params.set({ search: value })}
          placeholder={t("filters.search")}
          className="lg:w-56"
        />
        {filtered && (
          <Button variant="ghost" onClick={reset}>
            {t("filters.reset")}
          </Button>
        )}
      </div>
      {badCustomRange && <p className="text-sm text-destructive">{t("filters.badRange")}</p>}
      {entityType && entityId && (
        <p className="text-sm text-muted-foreground">
          {t("filters.recordOnly", { record: isolate(`${labels.entity(entityType)} #${entityId}`) })}
        </p>
      )}

      {logs.isError ? (
        <QueryError
          title={t("loadError")}
          error={logs.error}
          onRetry={() => void logs.refetch()}
          retrying={logs.isFetching}
        />
      ) : (
        <DataTable
          label={t("title")}
          columns={columns}
          data={data?.items}
          getRowId={(l) => String(l.id)}
          isPending={logs.isPending}
          isFetching={logs.isFetching}
          skeletonRows={10}
          emptyState={
            filtered ? (
              <EmptyState
                icon={SearchX}
                title={t("empty.filteredTitle")}
                description={t("empty.filtered")}
                action={
                  <Button variant="outline" onClick={reset}>
                    {t("filters.reset")}
                  </Button>
                }
              />
            ) : (
              <EmptyState icon={ScrollText} title={t("empty.title")} description={t("empty.description")} />
            )
          }
          footer={
            data && (
              <DataTablePagination
                page={data.page}
                pageSize={data.pageSize}
                totalCount={data.totalCount}
                totalPages={data.totalPages}
                itemLabel={t("itemLabel")}
                onPageChange={setPage}
                onPageSizeChange={(size) =>
                  params.set({ pageSize: size === DEFAULT_PAGE_SIZE ? null : size })
                }
              />
            )
          }
        />
      )}

      <AuditLogDetailsSheet
        open={details.open}
        onOpenChange={details.setOpen}
        log={details.item}
        onShowRecordHistory={(type, id) => {
          details.setOpen(false);
          params.set({ entityType: type, entityId: id, range: "all", action: null, actor: null, search: null });
        }}
      />
    </div>
  );
}
