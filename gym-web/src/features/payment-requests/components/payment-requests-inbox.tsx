"use client";

import { useCallback, useMemo } from "react";
import { Image as ImageIcon, Inbox, SearchX } from "lucide-react";
import { useTranslations } from "next-intl";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { DataTable, createColumns } from "@/components/data-table/data-table";
import { DataTablePagination } from "@/components/data-table/data-table-pagination";
import { SearchInput } from "@/components/data-table/search-input";
import { EmptyState } from "@/components/shared/empty-state";
import { LocalizedText } from "@/components/shared/localized-text";
import { PageHeader } from "@/components/shared/page-header";
import { QueryError } from "@/components/shared/query-error";
import { RequestStatusBadge } from "@/features/payment-requests/components/request-status-badge";
import { RequestStart } from "@/features/payment-requests/components/request-start";
import { ReviewRequestSheet } from "@/features/payment-requests/components/review-request-sheet";
import { usePaymentRequestCounts, usePaymentRequests } from "@/features/payment-requests/queries";
import type {
  PaymentRequestResponse,
  PaymentRequestStatus,
} from "@/features/payment-requests/types";
import { PAYMENT_METHOD_ICON, usePaymentLabels } from "@/features/payments/payment-meta";
import { useDialogState } from "@/hooks/use-dialog-state";
import { useFormat } from "@/hooks/use-format";
import { pageSizeFrom, useClampPage, useListParams } from "@/hooks/use-list-params";
import { Link } from "@/i18n/navigation";

const col = createColumns<PaymentRequestResponse>();
const DEFAULT_PAGE_SIZE = 20;

/** The inbox tabs and the status each one asks the API for (null = every status). */
const TABS = {
  pending: "PendingReview",
  approved: "Approved",
  rejected: "Rejected",
  awaiting: "AwaitingPayment",
  all: null,
} as const satisfies Record<string, PaymentRequestStatus | null>;
type Tab = keyof typeof TABS;

/** /dashboard/payment-requests: members' transfers waiting for a check, and what was decided. */
export function PaymentRequestsInbox() {
  const t = useTranslations("PaymentRequests");
  const f = useFormat();
  const labels = usePaymentLabels();
  const params = useListParams();
  const rawTab = params.string("tab", "pending");
  const tab: Tab = rawTab in TABS ? (rawTab as Tab) : "pending";
  const search = params.string("search");
  const page = params.number("page", 1);
  const pageSize = pageSizeFrom(params, DEFAULT_PAGE_SIZE);

  const counts = usePaymentRequestCounts();
  const requests = usePaymentRequests({ status: TABS[tab], search, page, pageSize });
  const review = useDialogState<PaymentRequestResponse>();
  const { set: setParams } = params;
  const setPage = useCallback((next: number) => setParams({ page: next }), [setParams]);
  useClampPage(requests.data, page, setPage);

  const pendingCount = counts.data?.pendingReview ?? 0;
  const awaitingCount = counts.data?.awaitingPayment ?? 0;
  // The "awaiting online payment" tab only matters while some exist (or when it's open).
  const showAwaiting = awaitingCount > 0 || tab === "awaiting";

  const columns = useMemo(
    () => [
      col.accessor("createdAt", {
        header: t("columns.date"),
        cell: (info) => (
          <span className="whitespace-nowrap text-muted-foreground">
            {f.dateTime(info.getValue())}
          </span>
        ),
      }),
      col.accessor("memberName", {
        header: t("columns.member"),
        cell: ({ row }) => (
          <div className="min-w-0">
            <Link
              href={`/dashboard/members/${row.original.memberId}`}
              className="font-medium hover:underline"
            >
              <bdi>{row.original.memberName}</bdi>
            </Link>
            <p className="text-xs text-muted-foreground" dir="ltr">
              <bdi>{row.original.memberPhone}</bdi>
            </p>
          </div>
        ),
      }),
      col.accessor("planName", {
        header: t("columns.plan"),
        meta: { className: "hidden lg:table-cell" },
        cell: ({ row }) => (
          <LocalizedText en={row.original.planName} ar={row.original.planNameAr} />
        ),
      }),
      col.accessor("amount", {
        header: t("columns.amount"),
        meta: { className: "text-end" },
        cell: (info) => (
          <span className="font-semibold tabular-nums">{f.money(info.getValue())}</span>
        ),
      }),
      col.accessor("method", {
        header: t("columns.method"),
        meta: { className: "hidden md:table-cell" },
        cell: ({ row }) => {
          const Icon = PAYMENT_METHOD_ICON[row.original.method];
          return (
            <div className="space-y-0.5 text-sm">
              <span className="inline-flex items-center gap-1.5">
                <Icon className="size-4 text-muted-foreground" aria-hidden />
                {labels.method(row.original.method)}
              </span>
              {row.original.reference && (
                <p className="font-mono text-xs text-muted-foreground">
                  <bdi dir="ltr">{row.original.reference}</bdi>
                </p>
              )}
            </div>
          );
        },
      }),
      col.accessor("startsOn", {
        header: t("columns.start"),
        meta: { className: "hidden md:table-cell" },
        cell: ({ row }) => (
          <RequestStart
            request={row.original}
            audience="staff"
            className="block max-w-48 text-sm"
          />
        ),
      }),
      col.accessor("hasProof", {
        header: () => <span className="sr-only">{t("columns.proof")}</span>,
        meta: { className: "hidden sm:table-cell w-10" },
        cell: (info) =>
          info.getValue() ? (
            <ImageIcon
              className="size-4 text-muted-foreground"
              aria-label={t("hasProof")}
              role="img"
            />
          ) : null,
      }),
      col.accessor("status", {
        header: t("columns.status"),
        cell: ({ row }) => (
          <div className="space-y-0.5">
            <RequestStatusBadge status={row.original.status} />
            {row.original.status === "Approved" && row.original.reviewedBy && (
              <p className="text-xs text-muted-foreground">
                {t("approvedBy", { name: row.original.reviewedBy })}
              </p>
            )}
          </div>
        ),
      }),
      col.display({
        id: "actions",
        header: () => <span className="sr-only">{t("columns.actions")}</span>,
        meta: { className: "text-end" },
        cell: ({ row }) => (
          <Button
            size="sm"
            variant={row.original.status === "PendingReview" ? "default" : "outline"}
            onClick={() => review.show(row.original)}
          >
            {row.original.status === "PendingReview" ? t("reviewAction") : t("viewAction")}
          </Button>
        ),
      }),
    ],
    [t, f, labels, review],
  );

  const filtered = Boolean(search);

  return (
    <div className="space-y-6">
      <PageHeader title={t("title")} description={t("description")} />

      <Tabs
        value={tab}
        onValueChange={(value) => params.set({ tab: value === "pending" ? null : value })}
      >
        <TabsList className="h-auto! flex-wrap">
          <TabsTrigger value="pending">
            {t("tabs.pending")}
            {pendingCount > 0 && (
              <Badge className="ms-1 h-4 min-w-4 px-1 tabular-nums">{f.number(pendingCount)}</Badge>
            )}
          </TabsTrigger>
          <TabsTrigger value="approved">{t("tabs.approved")}</TabsTrigger>
          <TabsTrigger value="rejected">{t("tabs.rejected")}</TabsTrigger>
          {showAwaiting && (
            <TabsTrigger value="awaiting">
              {t("tabs.awaiting")}
              {awaitingCount > 0 && (
                <Badge variant="secondary" className="ms-1 h-4 min-w-4 px-1 tabular-nums">
                  {f.number(awaitingCount)}
                </Badge>
              )}
            </TabsTrigger>
          )}
          <TabsTrigger value="all">{t("tabs.all")}</TabsTrigger>
        </TabsList>
      </Tabs>

      <SearchInput
        value={search}
        onChange={(value) => params.set({ search: value })}
        placeholder={t("searchPlaceholder")}
        className="sm:max-w-sm"
      />

      {requests.isError ? (
        <QueryError
          title={t("loadError")}
          error={requests.error}
          onRetry={() => void requests.refetch()}
          retrying={requests.isFetching}
        />
      ) : (
        <DataTable
          label={t("title")}
          columns={columns}
          data={requests.data?.items}
          getRowId={(row) => String(row.id)}
          isPending={requests.isPending}
          isFetching={requests.isFetching}
          onRowClick={review.show}
          emptyState={
            filtered ? (
              <EmptyState
                icon={SearchX}
                title={t("noMatchTitle")}
                description={t("noMatchBody")}
                action={
                  <Button variant="outline" onClick={() => params.set({ search: null })}>
                    {t("clearSearch")}
                  </Button>
                }
              />
            ) : (
              <EmptyState
                icon={Inbox}
                title={tab === "pending" ? t("emptyPendingTitle") : t("emptyTitle")}
                description={tab === "pending" ? t("emptyPendingBody") : t("emptyBody")}
              />
            )
          }
          footer={
            requests.data && (
              <DataTablePagination
                page={page}
                pageSize={pageSize}
                totalCount={requests.data.totalCount}
                totalPages={requests.data.totalPages}
                itemLabel={t("itemLabel")}
                onPageChange={setPage}
                onPageSizeChange={(size) => params.set({ pageSize: size })}
              />
            )
          }
        />
      )}

      <ReviewRequestSheet open={review.open} onOpenChange={review.setOpen} request={review.item} />
    </div>
  );
}
