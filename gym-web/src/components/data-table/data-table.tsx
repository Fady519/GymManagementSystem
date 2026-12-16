"use client";

import { ArrowDown, ArrowUp, ArrowUpDown, SearchX } from "lucide-react";
import { useTranslations } from "next-intl";
import {
  createColumnHelper,
  tableFeatures,
  useTable,
  type ColumnDef,
  type RowData,
} from "@tanstack/react-table";
import { EmptyState } from "@/components/shared/empty-state";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { cn } from "@/lib/utils";

/** Extra settings a column can have (TanStack calls them "meta"). */
export type DataColumnMeta = {
  /** The API's sort key for this column. When set (and the table has `sort`), the header is a sort button. */
  sortKey?: string;
  /** Classes for this column's header and cells, e.g. "text-end" or "hidden md:table-cell". */
  className?: string;
  /**
   * Where this column goes in the phone layout (below `md` each row is a card, not a table row):
   * "title" = the card's heading (default: the first column), "actions" = top corner of the card,
   * always visible (default: the column with id "actions"), "hidden" = left out of the card,
   * "field" = a "label: value" line (default for everything else, including columns the table
   * hides on small screens, so nothing is lost on phones).
   */
  card?: "title" | "actions" | "field" | "hidden";
};

/**
 * TanStack Table v9 asks which features a table uses. We use none of its built-in features:
 * paging, sorting and searching happen on the server (the URL holds the state, the API does
 * the work), so the table only turns rows + column definitions into cells.
 */
const dataTableFeatures = tableFeatures({ columnMeta: {} as DataColumnMeta });
type Features = typeof dataTableFeatures;

/** Typed helper for writing a table's columns: `const col = createColumns<MemberListItem>()`. */
export function createColumns<TData extends RowData>() {
  return createColumnHelper<Features, TData>();
}

// Each column has its own value type (string, number...), so the list of columns needs `any` here.
// eslint-disable-next-line @typescript-eslint/no-explicit-any
export type DataColumns<TData extends RowData> = ColumnDef<Features, TData, any>[];

export type SortState = { key: string; desc: boolean };

type DataTableProps<TData extends RowData> = {
  /** Read by screen readers, e.g. "Members". */
  label: string;
  columns: DataColumns<TData>;
  /** undefined while the first page is loading. */
  data: TData[] | undefined;
  getRowId: (row: TData) => string;
  /** True on the very first load: shows skeleton rows. */
  isPending: boolean;
  /** True while a new page/filter is loading: the old rows stay visible but dimmed. */
  isFetching?: boolean;
  /** Shown instead of the rows when the list is empty (default: a translated "No results"). */
  emptyState?: React.ReactNode;
  sort?: SortState;
  onSortChange?: (key: string) => void;
  /** Makes the whole row clickable (e.g. open the details page). */
  onRowClick?: (row: TData) => void;
  /** Usually <DataTablePagination />. */
  footer?: React.ReactNode;
  skeletonRows?: number;
};

// One shared empty array: a new [] on every render would make the table rebuild its rows each time.
const NO_ROWS: never[] = [];

/** Clicks on these (or inside them) do their own thing and must not also open the row. */
const INTERACTIVE =
  "a, button, input, label, [role='menuitem'], [role='switch'], [role='checkbox']";

/**
 * The one table used by every admin list: skeleton on first load, dimmed rows while
 * refetching, an empty state, sortable headers and an optional pagination footer.
 */
export function DataTable<TData extends RowData>({
  label,
  columns,
  data,
  getRowId,
  isPending,
  isFetching = false,
  emptyState,
  sort,
  onSortChange,
  onRowClick,
  footer,
  skeletonRows = 8,
}: DataTableProps<TData>) {
  const t = useTranslations("DataTable");
  const table = useTable({
    features: dataTableFeatures,
    columns,
    data: data ?? NO_ROWS,
    getRowId: (row) => getRowId(row),
  });

  const rows = table.getRowModel().rows;
  const columnCount = columns.length;
  const headers = table.getHeaderGroups()[0]?.headers ?? [];
  const headerById = new Map(headers.map((header) => [header.column.id, header]));
  const cardRole = (columnId: string, index: number): NonNullable<DataColumnMeta["card"]> => {
    const role = headerById.get(columnId)?.column.columnDef.meta?.card;
    if (role) return role;
    if (columnId === "actions") return "actions";
    return index === 0 ? "title" : "field";
  };
  const showCards = !isPending && rows.length > 0;

  const handleRowClick = (event: React.MouseEvent<HTMLElement>, row: TData) => {
    const target = event.target as HTMLElement;
    // React events bubble through portals (menus, dialogs), so ignore clicks that didn't
    // happen inside this row's own DOM, and clicks on buttons/links inside the row.
    if (!event.currentTarget.contains(target) || target.closest(INTERACTIVE)) return;
    onRowClick?.(row);
  };

  return (
    <div className="overflow-hidden rounded-xl border bg-card">
      {showCards && (
        // Phones: one card per row (label: value lines, actions always visible) instead of a
        // table that would scroll sideways and hide its last columns (the row menu) off screen.
        <ul
          aria-label={label}
          aria-busy={isFetching}
          className={cn("divide-y transition-opacity md:hidden", isFetching && "opacity-60")}
        >
          {rows.map((row) => {
            const cells = row.getAllCells().map((cell, index) => ({
              cell,
              role: cardRole(cell.column.id, index),
            }));
            const titles = cells.filter((c) => c.role === "title");
            const fields = cells.filter((c) => c.role === "field");
            const actions = cells.filter((c) => c.role === "actions");
            return (
              <li
                key={row.id}
                data-slot="data-card"
                onClick={onRowClick ? (event) => handleRowClick(event, row.original) : undefined}
                className={cn(
                  "flex items-start gap-2 p-4 text-sm transition-colors has-aria-expanded:bg-muted/50",
                  onRowClick && "cursor-pointer hover:bg-muted/50",
                )}
              >
                <div className="min-w-0 flex-1 space-y-3">
                  {titles.map(({ cell }) => (
                    <div key={cell.id} className="min-w-0 [&_*]:min-w-0">
                      <table.FlexRender cell={cell} />
                    </div>
                  ))}
                  {fields.length > 0 && (
                    <dl className="space-y-2">
                      {fields.map(({ cell }) => {
                        const header = headerById.get(cell.column.id);
                        return (
                          <div key={cell.id} className="flex items-center justify-between gap-3">
                            <dt className="shrink-0 text-xs font-medium text-muted-foreground">
                              {header && !header.isPlaceholder && (
                                <table.FlexRender header={header} />
                              )}
                            </dt>
                            <dd className="flex min-w-0 justify-end text-end">
                              <table.FlexRender cell={cell} />
                            </dd>
                          </div>
                        );
                      })}
                    </dl>
                  )}
                </div>
                {actions.length > 0 && (
                  <div className="-me-2 -mt-1.5 flex shrink-0 items-center">
                    {actions.map(({ cell }) => (
                      <table.FlexRender key={cell.id} cell={cell} />
                    ))}
                  </div>
                )}
              </li>
            );
          })}
        </ul>
      )}
      <Table
        aria-label={label}
        aria-busy={isPending || isFetching}
        containerClassName={cn(showCards && "hidden md:block")}
      >
        <TableHeader className="bg-muted/40">
          {table.getHeaderGroups().map((group) => (
            <TableRow key={group.id} className="hover:bg-transparent">
              {group.headers.map((header) => {
                const meta = header.column.columnDef.meta;
                const sortKey = meta?.sortKey;
                const sortable = Boolean(sortKey && sort && onSortChange);
                const active = sortable && sort?.key === sortKey;
                const SortIcon = !active ? ArrowUpDown : sort?.desc ? ArrowDown : ArrowUp;

                return (
                  <TableHead
                    key={header.id}
                    className={cn(
                      "h-11 text-xs font-semibold tracking-wide uppercase",
                      meta?.className,
                    )}
                    aria-sort={active ? (sort?.desc ? "descending" : "ascending") : undefined}
                  >
                    {header.isPlaceholder ? null : sortable ? (
                      <button
                        type="button"
                        onClick={() => onSortChange?.(sortKey!)}
                        className={cn(
                          "-ms-2 inline-flex items-center gap-1.5 rounded-md px-2 py-1 uppercase transition-colors hover:bg-muted hover:text-foreground",
                          active && "text-foreground",
                        )}
                      >
                        <table.FlexRender header={header} />
                        <SortIcon className={cn("size-3.5", !active && "opacity-50")} />
                      </button>
                    ) : (
                      <table.FlexRender header={header} />
                    )}
                  </TableHead>
                );
              })}
            </TableRow>
          ))}
        </TableHeader>

        <TableBody className={cn("transition-opacity", isFetching && !isPending && "opacity-60")}>
          {isPending ? (
            Array.from({ length: skeletonRows }, (_, i) => (
              <TableRow key={i} className="hover:bg-transparent">
                {Array.from({ length: columnCount }, (_, j) => (
                  <TableCell key={j} className="py-3.5">
                    <Skeleton className={cn("h-4", j === 0 ? "w-40" : "w-20")} />
                  </TableCell>
                ))}
              </TableRow>
            ))
          ) : rows.length === 0 ? (
            <TableRow className="hover:bg-transparent">
              {/* whitespace-normal: cells are nowrap by default, so long hints would be clipped on phones. */}
              <TableCell colSpan={columnCount} className="p-0 whitespace-normal">
                {emptyState ?? (
                  <EmptyState
                    icon={SearchX}
                    title={t("noResults")}
                    description={t("noResultsHint")}
                  />
                )}
              </TableCell>
            </TableRow>
          ) : (
            rows.map((row) => (
              <TableRow
                key={row.id}
                onClick={onRowClick ? (event) => handleRowClick(event, row.original) : undefined}
                className={cn(onRowClick && "cursor-pointer")}
              >
                {row.getAllCells().map((cell) => (
                  <TableCell
                    key={cell.id}
                    className={cn("py-3", cell.column.columnDef.meta?.className)}
                  >
                    <table.FlexRender cell={cell} />
                  </TableCell>
                ))}
              </TableRow>
            ))
          )}
        </TableBody>
      </Table>
      {footer}
    </div>
  );
}
