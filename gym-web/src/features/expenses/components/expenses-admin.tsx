"use client";

import dynamic from "next/dynamic";
import { useCallback, useMemo } from "react";
import { HandCoins, Hash, Lock, Pencil, Plus, SearchX, Trash2, TrendingDown } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Progress } from "@/components/ui/progress";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { DataTable, createColumns } from "@/components/data-table/data-table";
import { DataTablePagination } from "@/components/data-table/data-table-pagination";
import { RowActions } from "@/components/data-table/row-actions";
import { ConfirmDialog } from "@/components/shared/confirm-dialog";
import { EmptyState } from "@/components/shared/empty-state";
import { ExportButton } from "@/components/shared/export-button";
import { PageHeader } from "@/components/shared/page-header";
import { QueryError } from "@/components/shared/query-error";
import { StatCard, StatCardSkeleton } from "@/components/shared/stat-card";
import { useAuth } from "@/features/auth/hooks";
import type { ExpenseFilters } from "@/features/expenses/api";
import {
  EXPENSE_CATEGORIES,
  EXPENSE_CATEGORY_ICON,
  isExpenseCategory,
} from "@/features/expenses/expense-meta";
import { useDeleteExpense, useExpenseSummary, useExpenses } from "@/features/expenses/queries";
import { useDialogState } from "@/hooks/use-dialog-state";
import { useFormat } from "@/hooks/use-format";
import { useGymTime } from "@/hooks/use-gym-time";
import { pageSizeFrom, useClampPage, useListParams } from "@/hooks/use-list-params";
import { addDays, isPlainDate, startOfMonth } from "@/lib/gym-time";
import { toastError } from "@/lib/notify";
import { isOwner } from "@/lib/roles";
import type { ExpenseCategoryTotal, ExpenseResponse, ExpenseSummaryResponse } from "@/types";

// The form (zod + react-hook-form) opens on a click: downloaded after the page is on screen.
const ExpenseFormSheet = dynamic(
  () => import("@/features/expenses/components/expense-form-sheet").then((m) => m.ExpenseFormSheet),
  { ssr: false },
);

const col = createColumns<ExpenseResponse>();
const DEFAULT_PAGE_SIZE = 20;

/** The period choices; their labels are under Expenses.ranges.<value>. */
const RANGES = ["month", "lastMonth", "year", "all", "custom"] as const;
type Range = (typeof RANGES)[number];
const DEFAULT_RANGE: Range = "month";

/** A period -> gym-local days, both inclusive ("YYYY-MM-DD"), or null for no limit. */
function rangeToDays(
  range: Range,
  customFrom: string,
  customTo: string,
  today: string,
): { from: string | null; to: string | null } {
  switch (range) {
    case "month":
      return { from: startOfMonth(today), to: today };
    case "lastMonth": {
      const first = startOfMonth(addDays(startOfMonth(today), -1));
      return { from: first, to: addDays(startOfMonth(today), -1) };
    }
    case "year":
      return { from: `${today.slice(0, 4)}-01-01`, to: today };
    case "custom":
      return {
        from: isPlainDate(customFrom) ? customFrom : null,
        to: isPlainDate(customTo) ? customTo : null,
      };
    default:
      return { from: null, to: null };
  }
}

/** The owner's totals: what was spent in the period, how many expenses, and the biggest kind. */
function OwnerTotals({
  summary,
  periodText,
}: {
  summary: ReturnType<typeof useExpenseSummary>;
  periodText: string;
}) {
  const t = useTranslations("Expenses");
  const tEnums = useTranslations("Enums");
  const f = useFormat();

  if (summary.isPending) {
    return (
      <div className="grid gap-4 sm:grid-cols-3">
        {Array.from({ length: 3 }, (_, i) => (
          <StatCardSkeleton key={i} />
        ))}
      </div>
    );
  }
  if (summary.isError) {
    return (
      <QueryError
        title={t("totalsError")}
        error={summary.error}
        onRetry={() => void summary.refetch()}
        retrying={summary.isFetching}
      />
    );
  }

  const data: ExpenseSummaryResponse = summary.data;
  const top: ExpenseCategoryTotal | undefined = data.byCategory[0];
  return (
    <div className="grid gap-4 lg:grid-cols-3">
      <div className="grid gap-4 sm:grid-cols-2 lg:col-span-2 lg:grid-cols-2">
        <StatCard
          icon={TrendingDown}
          tone="destructive"
          label={t("stats.total")}
          value={f.money(data.total)}
          hint={t("stats.totalHint", { period: periodText })}
        />
        <StatCard
          icon={Hash}
          tone="warning"
          label={t("stats.count")}
          value={f.number(data.count)}
          hint={
            top
              ? t("stats.top", {
                  category: tEnums(`ExpenseCategory.${top.category}`),
                  amount: f.money(top.total),
                })
              : t("stats.noneYet")
          }
        />
      </div>
      <CategoryBreakdown totals={data.byCategory} total={data.total} />
    </div>
  );
}

/** Where the money went: one bar per category, biggest first. */
function CategoryBreakdown({ totals, total }: { totals: ExpenseCategoryTotal[]; total: number }) {
  const t = useTranslations("Expenses");
  const tEnums = useTranslations("Enums");
  const f = useFormat();
  return (
    <Card>
      <CardHeader>
        <CardTitle>{t("byCategory.title")}</CardTitle>
        <CardDescription>{t("byCategory.description")}</CardDescription>
      </CardHeader>
      <CardContent>
        {totals.length === 0 ? (
          <p className="py-4 text-center text-sm text-muted-foreground">{t("byCategory.empty")}</p>
        ) : (
          <ul className="space-y-3">
            {totals.map((row) => {
              const Icon = EXPENSE_CATEGORY_ICON[row.category];
              const share = total > 0 ? Math.round((row.total / total) * 100) : 0;
              const label = tEnums(`ExpenseCategory.${row.category}`);
              return (
                <li key={row.category} className="space-y-1.5">
                  <div className="flex items-center justify-between gap-3 text-sm">
                    <span className="flex items-center gap-2">
                      <Icon className="size-4 text-muted-foreground" aria-hidden />
                      {label}
                    </span>
                    <span className="font-semibold tabular-nums">{f.money(row.total)}</span>
                  </div>
                  <Progress value={share} aria-label={t("byCategory.share", { category: label })} />
                </li>
              );
            })}
          </ul>
        )}
      </CardContent>
    </Card>
  );
}

/**
 * /dashboard/expenses: money the gym spent (repairs, bills, rent...). The reports subtract it from
 * the revenue to give the profit. Staff enter expenses and see only theirs (no totals); the gym
 * owner sees every expense, the totals and the export.
 */
export function ExpensesAdmin() {
  const t = useTranslations("Expenses");
  const tEnums = useTranslations("Enums");
  const f = useFormat();
  const gt = useGymTime();
  const { user } = useAuth();
  const owner = user ? isOwner(user.roles) : false;
  const params = useListParams();

  const rawRange = params.string("range", DEFAULT_RANGE);
  const range: Range = (RANGES as readonly string[]).includes(rawRange)
    ? (rawRange as Range)
    : DEFAULT_RANGE;
  const customFrom = params.string("from");
  const customTo = params.string("to");
  const rawCategory = params.string("category");
  const category = isExpenseCategory(rawCategory) ? rawCategory : null;
  const page = params.number("page", 1);
  const pageSize = pageSizeFrom(params, DEFAULT_PAGE_SIZE);

  const today = gt.today();
  const days = rangeToDays(range, customFrom, customTo, today);
  const badCustomRange =
    range === "custom" && days.from !== null && days.to !== null && days.to < days.from;
  const filters: ExpenseFilters = {
    from: days.from,
    to: badCustomRange ? null : days.to,
    category,
  };

  const summary = useExpenseSummary(filters, owner && !badCustomRange);
  const expenses = useExpenses({ ...filters, page, pageSize });
  const deleteExpense = useDeleteExpense();
  const form = useDialogState<ExpenseResponse>();
  const confirmDelete = useDialogState<ExpenseResponse>();
  const { show: showForm } = form;
  const { show: showDelete } = confirmDelete;
  const { set: setParams } = params;
  const setPage = useCallback((next: number) => setParams({ page: next }), [setParams]);
  useClampPage(expenses.data, page, setPage);

  const columns = useMemo(
    () =>
      col.columns([
        col.accessor("spentOn", {
          header: t("columns.day"),
          meta: { card: "field" },
          cell: ({ getValue }) => (
            <span className="whitespace-nowrap">{f.plainDate(getValue())}</span>
          ),
        }),
        col.accessor("category", {
          header: t("columns.category"),
          meta: { card: "title" },
          cell: ({ row }) => {
            const Icon = EXPENSE_CATEGORY_ICON[row.original.category];
            return (
              <span className="flex items-center gap-3 font-medium">
                <span className="flex size-8 shrink-0 items-center justify-center rounded-lg bg-destructive/10 text-destructive">
                  <Icon className="size-4" />
                </span>
                <span className="min-w-0">
                  <span className="block">
                    {tEnums(`ExpenseCategory.${row.original.category}`)}
                  </span>
                  {row.original.description && (
                    <bdi className="line-clamp-1 block text-xs font-normal text-muted-foreground">
                      {row.original.description}
                    </bdi>
                  )}
                </span>
              </span>
            );
          },
        }),
        col.accessor("amount", {
          header: t("columns.amount"),
          meta: { className: "text-end" },
          cell: ({ getValue }) => (
            <span className="font-semibold tabular-nums">{f.money(getValue())}</span>
          ),
        }),
        // Who entered it: only the owner sees everyone's expenses (staff see only their own).
        ...(owner
          ? [
              col.accessor("createdBy", {
                header: t("columns.enteredBy"),
                meta: { className: "hidden lg:table-cell" },
                cell: ({ row }) => (
                  <div className="text-muted-foreground">
                    <bdi>{row.original.createdBy ?? "—"}</bdi>
                    <p className="text-xs tabular-nums">{f.dateTime(row.original.createdAt)}</p>
                  </div>
                ),
              }),
            ]
          : []),
        col.display({
          id: "actions",
          header: () => <span className="sr-only">{t("columns.actions")}</span>,
          meta: { className: "w-12 text-end", card: "actions" },
          cell: ({ row }) =>
            row.original.canEdit ? (
              <RowActions
                label={t("actions.label", { day: f.plainDate(row.original.spentOn) })}
                actions={[
                  {
                    label: t("actions.edit"),
                    icon: Pencil,
                    onSelect: () => showForm(row.original),
                  },
                  {
                    label: t("actions.delete"),
                    icon: Trash2,
                    destructive: true,
                    onSelect: () => showDelete(row.original),
                  },
                ]}
              />
            ) : (
              <span className="flex justify-end text-muted-foreground" title={t("locked")}>
                <Lock className="size-4" aria-label={t("locked")} />
              </span>
            ),
        }),
      ]),
    [t, tEnums, f, owner, showForm, showDelete],
  );

  const filtered = range !== DEFAULT_RANGE || Boolean(category);
  const reset = () => params.set({ range: null, from: null, to: null, category: null });
  const periodText =
    range === "custom" && days.from && days.to && !badCustomRange
      ? t("period.between", { from: f.plainDate(days.from), to: f.plainDate(days.to) })
      : t(`period.${range}`);
  const toDelete = confirmDelete.item;

  return (
    <div className="space-y-6">
      <PageHeader
        title={t("title")}
        description={owner ? t("descriptionOwner") : t("descriptionStaff")}
        actions={
          <>
            {owner && (
              <ExportButton
                name="expenses"
                itemLabel={t("itemLabel")}
                filters={filters}
                disabled={badCustomRange || summary.data?.count === 0}
              />
            )}
            <Button onClick={() => form.show(null)}>
              <Plus /> {t("add")}
            </Button>
          </>
        }
      />

      <div className="flex flex-col gap-3 lg:flex-row lg:flex-wrap lg:items-center">
        <Select
          value={range}
          onValueChange={(value) =>
            params.set({ range: value === DEFAULT_RANGE ? null : value, page: null })
          }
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
              max={customTo || today}
              onChange={(event) => params.set({ from: event.target.value || null, page: null })}
              className="w-40"
            />
            <span className="text-sm text-muted-foreground">{t("filters.to")}</span>
            <Input
              type="date"
              aria-label={t("filters.toLabel")}
              value={customTo}
              min={customFrom || undefined}
              max={today}
              onChange={(event) => params.set({ to: event.target.value || null, page: null })}
              className="w-40"
            />
          </div>
        )}
        <Select
          value={category ?? "all"}
          onValueChange={(value) =>
            params.set({ category: value === "all" ? null : value, page: null })
          }
        >
          <SelectTrigger className="w-full lg:w-48" aria-label={t("filters.category")}>
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">{t("filters.allCategories")}</SelectItem>
            {EXPENSE_CATEGORIES.map(({ value, icon: Icon }) => (
              <SelectItem key={value} value={value}>
                <Icon className="text-muted-foreground" />
                {tEnums(`ExpenseCategory.${value}`)}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        {filtered && (
          <Button variant="ghost" onClick={reset}>
            {t("filters.reset")}
          </Button>
        )}
      </div>
      {badCustomRange && <p className="text-sm text-destructive">{t("filters.badRange")}</p>}

      {owner ? (
        !badCustomRange && <OwnerTotals summary={summary} periodText={periodText} />
      ) : (
        <p className="flex items-start gap-2 rounded-lg border bg-muted/40 p-3 text-sm text-muted-foreground">
          <Lock className="mt-0.5 size-4 shrink-0" aria-hidden />
          {t("staffNote")}
        </p>
      )}

      {expenses.isError ? (
        <QueryError
          title={t("loadError")}
          error={expenses.error}
          onRetry={() => void expenses.refetch()}
          retrying={expenses.isFetching}
        />
      ) : (
        <DataTable
          label={t("title")}
          columns={columns}
          data={expenses.data?.items}
          getRowId={(e) => String(e.id)}
          isPending={expenses.isPending}
          isFetching={expenses.isFetching}
          skeletonRows={8}
          onRowClick={(e) => e.canEdit && form.show(e)}
          emptyState={
            filtered ? (
              <EmptyState
                icon={SearchX}
                title={t("noMatchTitle")}
                description={t("noMatchBody", { period: periodText })}
                action={
                  <Button variant="outline" onClick={reset}>
                    {t("filters.resetAll")}
                  </Button>
                }
              />
            ) : (
              <EmptyState
                icon={HandCoins}
                title={t("emptyTitle")}
                description={t("emptyBody")}
                action={
                  <Button onClick={() => form.show(null)}>
                    <Plus /> {t("add")}
                  </Button>
                }
              />
            )
          }
          footer={
            expenses.data && (
              <DataTablePagination
                page={expenses.data.page}
                pageSize={expenses.data.pageSize}
                totalCount={expenses.data.totalCount}
                totalPages={expenses.data.totalPages}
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

      <ExpenseFormSheet open={form.open} onOpenChange={form.setOpen} expense={form.item} />

      <ConfirmDialog
        open={confirmDelete.open}
        onOpenChange={confirmDelete.setOpen}
        title={t("delete.title")}
        description={
          toDelete
            ? t("delete.description", {
                amount: f.money(toDelete.amount),
                category: tEnums(`ExpenseCategory.${toDelete.category}`),
                day: f.plainDate(toDelete.spentOn),
              })
            : ""
        }
        confirmLabel={t("actions.delete")}
        destructive
        pending={deleteExpense.isPending}
        onConfirm={() => {
          if (!toDelete) return;
          deleteExpense.mutate(toDelete.id, {
            onSuccess: () => toast.success(t("delete.done")),
            onError: (error) => toastError(t("delete.failed"), error),
            onSettled: () => confirmDelete.setOpen(false),
          });
        }}
      />
    </div>
  );
}
