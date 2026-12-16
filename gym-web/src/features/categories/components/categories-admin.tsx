"use client";

import dynamic from "next/dynamic";
import { useMemo } from "react";
import { Pencil, Plus, Tags, Trash2 } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { DataTable, createColumns } from "@/components/data-table/data-table";
import { RowActions } from "@/components/data-table/row-actions";
import { ConfirmDialog } from "@/components/shared/confirm-dialog";
import { EmptyState } from "@/components/shared/empty-state";
import { PageHeader } from "@/components/shared/page-header";
import { QueryError } from "@/components/shared/query-error";
import { useCategories, useDeleteCategory } from "@/features/categories/queries";
import { useDialogState } from "@/hooks/use-dialog-state";
import { useFormat } from "@/hooks/use-format";
import { toastError } from "@/lib/notify";
import { isolate } from "@/lib/bidi";
import { localized, localizedText } from "@/lib/localized";
import type { CategoryResponse } from "@/types";
import { Link } from "@/i18n/navigation";

// The forms (zod + react-hook-form) open on a click: downloaded right after the page is on screen
// (always rendered, closed), not with the page itself.
const CategoryFormSheet = dynamic(
  () =>
    import("@/features/categories/components/category-form-sheet").then((m) => m.CategoryFormSheet),
  { ssr: false },
);

const col = createColumns<CategoryResponse>();

/** The program's name in the page language (falling back to the other language). */
function categoryName(category: CategoryResponse, locale: string): string {
  return localizedText(locale, category.name, category.nameAr);
}

/** For rich messages: <bdi>name</bdi> keeps a stored name's own direction inside a translated sentence. */
const bdi = (chunks: React.ReactNode) => <bdi>{chunks}</bdi>;

/** The admin categories page: the types of classes the gym offers (Yoga, Boxing...). */
export function CategoriesAdmin() {
  const t = useTranslations("Categories");
  const f = useFormat();
  const locale = useLocale();
  const categories = useCategories();
  const deleteCategory = useDeleteCategory();
  const form = useDialogState<CategoryResponse>();
  const confirmDelete = useDialogState<CategoryResponse>();
  const { show: showForm } = form;
  const { show: showDelete } = confirmDelete;

  const columns = useMemo(
    () =>
      col.columns([
        col.accessor("name", {
          header: t("columns.category"),
          cell: ({ row }) => (
            <span className="flex items-center gap-3 font-medium">
              <span className="flex size-8 items-center justify-center rounded-lg bg-primary/10 text-primary">
                <Tags className="size-4" />
              </span>
              <span className="min-w-0">
                <bdi className="block">{categoryName(row.original, locale)}</bdi>
                {localized(locale, row.original.description, row.original.descriptionAr) && (
                  <bdi className="line-clamp-1 block text-xs font-normal text-muted-foreground">
                    {localized(locale, row.original.description, row.original.descriptionAr)}
                  </bdi>
                )}
              </span>
            </span>
          ),
        }),
        col.accessor("trainersCount", {
          header: t("columns.trainers"),
          cell: ({ row }) =>
            row.original.trainersCount > 0 ? (
              // Opens the trainers list already filtered to this category.
              <Link
                href={`/dashboard/trainers?categoryId=${row.original.id}`}
                className="font-medium text-primary underline-offset-4 hover:underline"
              >
                {t("trainerCount", { count: row.original.trainersCount })}
              </Link>
            ) : (
              <span className="text-muted-foreground">{t("noTrainers")}</span>
            ),
        }),
        col.accessor("createdAt", {
          header: t("columns.added"),
          meta: { className: "hidden sm:table-cell" },
          cell: ({ getValue }) => (
            <span className="text-muted-foreground">{f.date(getValue())}</span>
          ),
        }),
        col.display({
          id: "actions",
          header: () => <span className="sr-only">{t("columns.actions")}</span>,
          meta: { className: "w-12 text-end" },
          cell: ({ row }) => (
            <RowActions
              label={t("actions.label", { name: isolate(categoryName(row.original, locale)) })}
              actions={[
                {
                  label: t("actions.rename"),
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
          ),
        }),
      ]),
    [t, f, locale, showForm, showDelete],
  );

  const data = categories.data;
  const totalTrainers = data?.reduce((sum, c) => sum + c.trainersCount, 0) ?? 0;
  const toDelete = confirmDelete.item;

  return (
    <div className="space-y-6">
      <PageHeader
        title={t("title")}
        description={
          data && data.length > 0
            ? t("descriptionCount", { count: data.length, trainers: totalTrainers })
            : t("description")
        }
        actions={
          <Button onClick={() => form.show(null)}>
            <Plus /> {t("add")}
          </Button>
        }
      />

      {categories.isError ? (
        <QueryError
          title={t("loadError")}
          error={categories.error}
          onRetry={() => void categories.refetch()}
          retrying={categories.isFetching}
        />
      ) : (
        <DataTable
          label={t("title")}
          columns={columns}
          data={data}
          getRowId={(c) => String(c.id)}
          isPending={categories.isPending}
          isFetching={categories.isFetching}
          skeletonRows={5}
          onRowClick={(c) => form.show(c)}
          emptyState={
            <EmptyState
              icon={Tags}
              title={t("empty.title")}
              description={t("empty.description")}
              action={
                <Button onClick={() => form.show(null)}>
                  <Plus /> {t("empty.action")}
                </Button>
              }
            />
          }
        />
      )}

      <CategoryFormSheet open={form.open} onOpenChange={form.setOpen} category={form.item} />

      <ConfirmDialog
        open={confirmDelete.open}
        onOpenChange={confirmDelete.setOpen}
        title={t("delete.title", { name: isolate(toDelete ? categoryName(toDelete, locale) : "") })}
        // The API refuses while trainers are assigned: say why and offer only "Close".
        blocked={Boolean(toDelete && toDelete.trainersCount > 0)}
        description={
          toDelete && toDelete.trainersCount > 0
            ? t.rich("delete.hasTrainers", {
                count: toDelete.trainersCount,
                name: categoryName(toDelete, locale),
                bdi,
              })
            : t("delete.description")
        }
        confirmLabel={t("actions.delete")}
        destructive
        pending={deleteCategory.isPending}
        onConfirm={() => {
          if (!toDelete) return;
          deleteCategory.mutate(toDelete.id, {
            onSuccess: () =>
              toast.success(t("delete.done", { name: isolate(categoryName(toDelete, locale)) })),
            onError: (error) =>
              toastError(
                t("delete.failed", { name: isolate(categoryName(toDelete, locale)) }),
                error,
              ),
            onSettled: () => confirmDelete.setOpen(false),
          });
        }}
      />
    </div>
  );
}
