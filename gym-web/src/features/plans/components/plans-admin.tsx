"use client";

import dynamic from "next/dynamic";
import { useMemo } from "react";
import { BadgePercent, Check, Pencil, Plus, Trash2 } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Switch } from "@/components/ui/switch";
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { DataTable, createColumns } from "@/components/data-table/data-table";
import { RowActions } from "@/components/data-table/row-actions";
import { ConfirmDialog } from "@/components/shared/confirm-dialog";
import { EmptyState } from "@/components/shared/empty-state";
import { PageHeader } from "@/components/shared/page-header";
import { QueryError } from "@/components/shared/query-error";
import { useDeletePlan, usePlans, useSetPlanStatus } from "@/features/plans/queries";
import { useDialogState } from "@/hooks/use-dialog-state";
import { useFormat } from "@/hooks/use-format";
import { useListParams } from "@/hooks/use-list-params";
import { monthlyPrice } from "@/lib/format";
import { toastError } from "@/lib/notify";
import { isolate } from "@/lib/bidi";
import { localizedText } from "@/lib/localized";
import type { PlanFeatureDto, PlanResponse } from "@/types";

// The forms (zod + react-hook-form) open on a click: downloaded right after the page is on screen
// (always rendered, closed), not with the page itself.
const PlanFormSheet = dynamic(
  () => import("@/features/plans/components/plan-form-sheet").then((m) => m.PlanFormSheet),
  { ssr: false },
);

const col = createColumns<PlanResponse>();

/** The plan's name in the page language (falling back to the other language). */
function planName(plan: PlanResponse, locale: string): string {
  return localizedText(locale, plan.name, plan.nameAr);
}

/** How many "what's included" lines the table shows before "+N more". */
const FEATURES_SHOWN = 3;

/** A plan's features as small chips in the page language (falling back to the other language). */
function PlanFeatureChips({ features, locale }: { features: PlanFeatureDto[]; locale: string }) {
  const t = useTranslations("Plans");
  if (features.length === 0) return null;
  const extra = features.length - FEATURES_SHOWN;
  return (
    <ul className="mt-1.5 flex flex-wrap gap-1" aria-label={t("columns.features")}>
      {features.slice(0, FEATURES_SHOWN).map((feature, i) => (
        <li
          key={i}
          className="inline-flex max-w-48 items-center gap-1 rounded-full bg-muted px-2 py-0.5 text-xs text-muted-foreground"
        >
          <Check className="size-3 shrink-0 text-success" aria-hidden />
          <bdi className="truncate">{localizedText(locale, feature.textEn, feature.textAr)}</bdi>
        </li>
      ))}
      {extra > 0 && (
        <li className="rounded-full px-1.5 py-0.5 text-xs text-muted-foreground">
          {t("moreFeatures", { count: extra })}
        </li>
      )}
    </ul>
  );
}

type StatusFilter = "all" | "active" | "inactive";
const STATUS_FILTERS: StatusFilter[] = ["all", "active", "inactive"];

/**
 * The admin plans page. A gym has a handful of plans, so we load them all in one request and
 * filter in the browser (that also gives us the counts on the tabs). Lists that can grow
 * large (members, trainers) are filtered and paged by the API instead.
 */
export function PlansAdmin() {
  const t = useTranslations("Plans");
  const locale = useLocale();
  const f = useFormat();
  const params = useListParams();
  const rawStatus = params.string("status");
  // Anything else typed into the URL falls back to "all".
  const status: StatusFilter =
    rawStatus === "active" || rawStatus === "inactive" ? rawStatus : "all";

  const plans = usePlans();
  const setStatus = useSetPlanStatus();
  const deletePlan = useDeletePlan();
  const form = useDialogState<PlanResponse>();
  const confirmDelete = useDialogState<PlanResponse>();

  const all = plans.data;
  const counts = {
    all: all?.length ?? 0,
    active: all?.filter((p) => p.isActive).length ?? 0,
    inactive: all?.filter((p) => !p.isActive).length ?? 0,
  };
  const visible = useMemo(
    () =>
      all?.filter((p) =>
        status === "active" ? p.isActive : status === "inactive" ? !p.isActive : true,
      ),
    [all, status],
  );

  const cheapestMonthly = all
    ?.filter((p) => p.isActive)
    .reduce<number | null>((min, p) => {
      const perMonth = monthlyPrice(p.price, p.durationDays);
      return min === null || perMonth < min ? perMonth : min;
    }, null);

  const { mutate: changeStatus, isPending: statusPending, variables: statusVars } = setStatus;
  const { show: showForm } = form;
  const { show: showDelete } = confirmDelete;

  const columns = useMemo(
    () =>
      col.columns([
        col.accessor("name", {
          header: t("columns.plan"),
          cell: ({ row }) => (
            <div className="max-w-md min-w-48">
              <p className="font-medium">
                <bdi>{planName(row.original, locale)}</bdi>
              </p>
              <p className="line-clamp-1 text-xs text-muted-foreground">
                <bdi>
                  {localizedText(locale, row.original.description, row.original.descriptionAr)}
                </bdi>
              </p>
              <PlanFeatureChips features={row.original.features} locale={locale} />
            </div>
          ),
        }),
        col.accessor("durationDays", {
          header: t("columns.duration"),
          cell: ({ getValue }) => f.duration(getValue()),
        }),
        col.accessor("price", {
          header: t("columns.price"),
          cell: ({ getValue }) => (
            <span className="font-semibold tabular-nums">{f.money(getValue())}</span>
          ),
        }),
        col.display({
          id: "perMonth",
          header: t("columns.perMonth"),
          meta: { className: "hidden md:table-cell" },
          cell: ({ row }) => (
            <span className="text-muted-foreground tabular-nums">
              {f.money(monthlyPrice(row.original.price, row.original.durationDays))}
            </span>
          ),
        }),
        col.accessor("isActive", {
          header: t("columns.onSale"),
          cell: ({ row }) => {
            const plan = row.original;
            const busy = statusPending && statusVars?.id === plan.id;
            return (
              <div className="flex items-center gap-2">
                <Switch
                  checked={plan.isActive}
                  disabled={busy}
                  aria-label={t("onSaleLabel", { name: isolate(planName(plan, locale)) })}
                  onCheckedChange={(isActive) =>
                    changeStatus(
                      { id: plan.id, isActive },
                      {
                        onSuccess: (saved) =>
                          toast.success(
                            saved.isActive
                              ? t("status.onSale", { name: isolate(planName(saved, locale)) })
                              : t("status.hidden", { name: isolate(planName(saved, locale)) }),
                            {
                              description: saved.isActive
                                ? t("status.onSaleDescription")
                                : t("status.hiddenDescription"),
                            },
                          ),
                        onError: (error) => toastError(t("status.failed"), error),
                      },
                    )
                  }
                />
                <span className="hidden text-xs text-muted-foreground lg:inline">
                  {plan.isActive ? t("filters.active") : t("filters.inactive")}
                </span>
              </div>
            );
          },
        }),
        col.display({
          id: "actions",
          header: () => <span className="sr-only">{t("columns.actions")}</span>,
          meta: { className: "w-12 text-end" },
          cell: ({ row }) => (
            <RowActions
              label={t("actions.label", { name: isolate(planName(row.original, locale)) })}
              actions={[
                { label: t("actions.edit"), icon: Pencil, onSelect: () => showForm(row.original) },
                {
                  label: t("actions.delete"),
                  icon: Trash2,
                  destructive: true,
                  onSelect: () => showDelete(row.original),
                },
              ]}
            />
          ),
        }),
      ]),
    [t, f, locale, changeStatus, statusPending, statusVars, showForm, showDelete],
  );

  const toDelete = confirmDelete.item;

  return (
    <div className="space-y-6">
      <PageHeader
        title={t("title")}
        description={
          all
            ? counts.active > 0
              ? t("descriptionOnSale", {
                  active: counts.active,
                  total: counts.all,
                  price: f.money(cheapestMonthly ?? 0),
                })
              : t("descriptionNone")
            : t("description")
        }
        actions={
          <Button onClick={() => form.show(null)}>
            <Plus /> {t("add")}
          </Button>
        }
      />

      <Tabs
        value={status}
        onValueChange={(value) => params.set({ status: value === "all" ? null : value })}
      >
        <TabsList>
          {STATUS_FILTERS.map((filter) => (
            <TabsTrigger key={filter} value={filter}>
              {t(`filters.${filter}`)}
              <span className="ms-1.5 rounded-full bg-background/60 px-1.5 text-xs text-muted-foreground tabular-nums">
                {f.number(counts[filter])}
              </span>
            </TabsTrigger>
          ))}
        </TabsList>
      </Tabs>

      {plans.isError ? (
        <QueryError
          title={t("loadError")}
          error={plans.error}
          onRetry={() => void plans.refetch()}
          retrying={plans.isFetching}
        />
      ) : (
        <DataTable
          label={t("title")}
          columns={columns}
          data={visible}
          getRowId={(plan) => String(plan.id)}
          isPending={plans.isPending}
          isFetching={plans.isFetching}
          skeletonRows={4}
          onRowClick={(plan) => form.show(plan)}
          emptyState={
            counts.all === 0 ? (
              <EmptyState
                icon={BadgePercent}
                title={t("empty.title")}
                description={t("empty.description")}
                action={
                  <Button onClick={() => form.show(null)}>
                    <Plus /> {t("empty.action")}
                  </Button>
                }
              />
            ) : (
              <EmptyState
                icon={BadgePercent}
                title={status === "active" ? t("empty.activeTitle") : t("empty.inactiveTitle")}
                description={status === "active" ? t("empty.active") : t("empty.inactive")}
                action={
                  <Button variant="outline" onClick={() => params.set({ status: null })}>
                    {t("empty.showAll")}
                  </Button>
                }
              />
            )
          }
        />
      )}

      <PlanFormSheet open={form.open} onOpenChange={form.setOpen} plan={form.item} />

      <ConfirmDialog
        open={confirmDelete.open}
        onOpenChange={confirmDelete.setOpen}
        title={t("delete.title", { name: isolate(toDelete ? planName(toDelete, locale) : "") })}
        description={t("delete.description")}
        confirmLabel={t("actions.delete")}
        destructive
        pending={deletePlan.isPending}
        onConfirm={() => {
          if (!toDelete) return;
          deletePlan.mutate(toDelete.id, {
            onSuccess: () =>
              toast.success(t("delete.done", { name: isolate(planName(toDelete, locale)) })),
            onError: (error) =>
              toastError(t("delete.failed", { name: isolate(planName(toDelete, locale)) }), error),
            onSettled: () => confirmDelete.setOpen(false),
          });
        }}
      />
    </div>
  );
}
