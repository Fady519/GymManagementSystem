"use client";

import { useState } from "react";
import dynamic from "next/dynamic";
import {
  Ban,
  CalendarRange,
  ClipboardList,
  CreditCard,
  FileSpreadsheet,
  HandCoins,
  Loader2,
  Percent,
  PiggyBank,
  Printer,
  RefreshCcw,
  RotateCcw,
  ShoppingBag,
  Snowflake,
  TrendingDown,
  TrendingUp,
  UserPlus,
  Users,
  Wallet,
} from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { EmptyState } from "@/components/shared/empty-state";
import { PageHeader } from "@/components/shared/page-header";
import { QueryError } from "@/components/shared/query-error";
import { StatCard, StatCardSkeleton } from "@/components/shared/stat-card";
import { useGymName } from "@/features/gym/gym-context";
import { EXPENSE_CATEGORY_ICON } from "@/features/expenses/expense-meta";
import { PAYMENT_METHOD_ICON, usePaymentLabels } from "@/features/payments/payment-meta";
import type { ReportPeriod } from "@/features/reports/api";
import { useReport } from "@/features/reports/queries";
import {
  DAILY_CHART_MAX_DAYS,
  DEFAULT_REPORT_RANGE,
  MAX_REPORT_DAYS,
  REPORT_RANGES,
  daysInclusive,
  isReportRange,
  resolveReportPeriod,
  type ReportRange,
} from "@/features/reports/range";
import { usePrinting } from "@/features/reports/use-printing";
import { useFormat } from "@/hooks/use-format";
import { useGymTime } from "@/hooks/use-gym-time";
import { useListParams } from "@/hooks/use-list-params";
import { useNow } from "@/hooks/use-now";
import { isolateLtr } from "@/lib/bidi";
import { downloadExport } from "@/lib/download";
import { useLocalized } from "@/lib/localized";
import { toastError } from "@/lib/notify";
import { cn } from "@/lib/utils";
import type { ReportResponse } from "@/types";

// Recharts is downloaded after the page is on screen (next/dynamic, browser only).
const ReportRevenueChart = dynamic(
  () => import("./report-chart").then((m) => m.ReportRevenueChart),
  { ssr: false, loading: () => <Skeleton className="h-[280px] w-full rounded-lg" /> },
);

/** Cards and table blocks: no shadows on paper, and never cut in half by a page break. */
const PRINT_BLOCK = "print:break-inside-avoid print:shadow-none";

// ------------------------------------------------------------------------------------------
// Toolbar
// ------------------------------------------------------------------------------------------

/** "Export to Excel": GET /api/exports/report?from&to, saved through the shared download helper. */
function ExportReportButton({ period }: { period: ReportPeriod | null }) {
  const t = useTranslations("Reports");
  const tExport = useTranslations("Shared.export");
  const [busy, setBusy] = useState(false);

  const run = async () => {
    if (!period) return;
    setBusy(true);
    try {
      const fileName = await downloadExport("report", { from: period.from, to: period.to }, "Xlsx");
      toast.success(tExport("ready"), {
        description: tExport("saved", { file: isolateLtr(fileName) }),
      });
    } catch (error) {
      toastError(tExport("failed", { items: t("exportItems") }), error);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Button variant="outline" disabled={!period || busy} onClick={() => void run()}>
      {busy ? <Loader2 className="animate-spin" /> : <FileSpreadsheet />}
      {busy ? tExport("preparing") : t("exportExcel")}
    </Button>
  );
}

// ------------------------------------------------------------------------------------------
// Sections
// ------------------------------------------------------------------------------------------

function SectionTitle({ children }: { children: React.ReactNode }) {
  return <h2 className="text-lg font-semibold tracking-tight">{children}</h2>;
}

const KPI_GRID = "grid gap-4 sm:grid-cols-2 lg:grid-cols-4 print:grid-cols-4 print:gap-2";

function KpiSkeleton() {
  return (
    <div className="space-y-6">
      {[4, 4, 4].map((count, i) => (
        <div key={i} className={KPI_GRID}>
          {Array.from({ length: count }, (_, j) => (
            <StatCardSkeleton key={j} />
          ))}
        </div>
      ))}
      <Skeleton className="h-80 w-full rounded-xl" />
    </div>
  );
}

/** The key numbers, grouped: money (in, out and profit), memberships, attendance. */
function Kpis({ report }: { report: ReportResponse }) {
  const t = useTranslations("Reports.kpi");
  const f = useFormat();
  const { revenue, memberships, attendance } = report;
  const rate = attendance.attendanceRate;

  return (
    <div className="space-y-6 print:space-y-3">
      <section className="space-y-3 print:break-inside-avoid">
        <SectionTitle>{t("revenueTitle")}</SectionTitle>
        <div className="grid gap-4 sm:grid-cols-3 print:grid-cols-3 print:gap-2">
          <StatCard
            icon={Wallet}
            label={t("net")}
            value={f.money(revenue.net)}
            hint={t("netHint")}
          />
          <StatCard
            icon={HandCoins}
            tone="warning"
            label={t("expenses")}
            value={f.money(revenue.expenses)}
            hint={t("expensesHint")}
          />
          <StatCard
            icon={PiggyBank}
            tone={revenue.profit < 0 ? "destructive" : "success"}
            label={t("profit")}
            value={f.money(revenue.profit)}
            hint={t("profitHint")}
          />
        </div>
        <div className="grid gap-4 sm:grid-cols-3 print:grid-cols-3 print:gap-2">
          <StatCard
            icon={TrendingUp}
            tone="success"
            label={t("income")}
            value={f.money(revenue.income)}
          />
          <StatCard
            icon={TrendingDown}
            tone="destructive"
            label={t("refunds")}
            value={f.money(revenue.refunds)}
          />
          <StatCard
            icon={CreditCard}
            label={t("payments")}
            value={f.number(revenue.payments)}
            hint={t("paymentsHint")}
          />
        </div>
      </section>

      <section className="space-y-3 print:break-inside-avoid">
        <SectionTitle>{t("membershipsTitle")}</SectionTitle>
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-5 print:grid-cols-5 print:gap-2">
          <StatCard
            icon={UserPlus}
            label={t("newMembers")}
            value={f.number(memberships.newMembers)}
          />
          <StatCard
            icon={ShoppingBag}
            tone="success"
            label={t("sold")}
            value={f.number(memberships.sold)}
          />
          <StatCard icon={RefreshCcw} label={t("renewed")} value={f.number(memberships.renewed)} />
          <StatCard
            icon={Snowflake}
            tone="warning"
            label={t("frozen")}
            value={f.number(memberships.frozen)}
          />
          <StatCard
            icon={Ban}
            tone="destructive"
            label={t("cancelled")}
            value={f.number(memberships.cancelled)}
          />
        </div>
      </section>

      <section className="space-y-3 print:break-inside-avoid">
        <SectionTitle>{t("attendanceTitle")}</SectionTitle>
        <div className="grid gap-4 sm:grid-cols-3 print:grid-cols-3 print:gap-2">
          <StatCard
            icon={ClipboardList}
            label={t("checkIns")}
            value={f.number(attendance.checkIns)}
            hint={t("deniedHint", { count: attendance.deniedCheckIns })}
          />
          <StatCard
            icon={Users}
            label={t("uniqueVisitors")}
            value={f.number(attendance.uniqueVisitors)}
          />
          <StatCard
            icon={Percent}
            tone="success"
            label={t("attendanceRate")}
            value={rate === null ? "—" : f.percent(Math.round(rate))}
            hint={
              rate === null
                ? t("noClasses")
                : t("attendanceHint", {
                    attended: f.number(attendance.attended),
                    bookings: f.number(attendance.bookings),
                    noShows: f.number(attendance.noShows),
                  })
            }
          />
        </div>
      </section>
    </div>
  );
}

function LegendDot({ color, label }: { color: string; label: string }) {
  return (
    <span className="flex items-center gap-1.5 text-xs text-muted-foreground">
      {/* print-exact: browsers drop background colours on paper, and the dot is only a background. */}
      <span className="size-2.5 rounded-[3px] print-exact" style={{ background: color }} />
      {label}
    </span>
  );
}

function RevenueChartCard({ report, printing }: { report: ReportResponse; printing: boolean }) {
  const t = useTranslations("Reports.chart");
  const monthly = daysInclusive(report.from, report.to) > DAILY_CHART_MAX_DAYS;
  const empty = report.revenueByDay.every(
    (d) => d.income === 0 && d.refunds === 0 && d.expenses === 0,
  );

  return (
    <Card className={PRINT_BLOCK}>
      <CardHeader>
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="space-y-1">
            <CardTitle>{monthly ? t("titleMonthly") : t("titleDaily")}</CardTitle>
            <CardDescription>{t("description")}</CardDescription>
          </div>
          <div className="flex items-center gap-4">
            <LegendDot color="var(--chart-1)" label={t("income")} />
            <LegendDot color="var(--destructive)" label={t("refunds")} />
            <LegendDot color="var(--warning)" label={t("expenses")} />
          </div>
        </div>
      </CardHeader>
      <CardContent>
        {empty ? (
          <EmptyState
            icon={Wallet}
            title={t("emptyTitle")}
            description={t("empty")}
            className="py-10"
          />
        ) : (
          <ReportRevenueChart data={report.revenueByDay} printing={printing} />
        )}
      </CardContent>
    </Card>
  );
}

/** A card with a title and a table, or a short "nothing here" line. */
function TableCard({
  title,
  description,
  empty,
  emptyText,
  className,
  children,
}: {
  title: string;
  description?: string;
  empty: boolean;
  emptyText: string;
  className?: string;
  children: React.ReactNode;
}) {
  return (
    <Card className={cn("print:shadow-none", className)}>
      <CardHeader>
        <CardTitle>{title}</CardTitle>
        {description && <CardDescription>{description}</CardDescription>}
      </CardHeader>
      <CardContent>
        {empty ? (
          <p className="py-6 text-center text-sm text-muted-foreground">{emptyText}</p>
        ) : (
          children
        )}
      </CardContent>
    </Card>
  );
}

type ReportColumn<T> = {
  label: string;
  cell: (row: T) => React.ReactNode;
  /** Numbers: end-aligned with even digit widths. */
  num?: boolean;
  /** The column that sums the row up (net, attendance rate): bold. */
  strong?: boolean;
};

/**
 * A report table. The first column names the row. On phones (and never in print) each row
 * becomes a small card with "label: value" lines, so the last columns aren't cut off.
 */
function ReportTable<T>({
  columns,
  rows,
  rowKey,
}: {
  columns: ReportColumn<T>[];
  rows: T[];
  rowKey: (row: T, index: number) => string;
}) {
  const [first, ...rest] = columns;
  const cellClass = (column: ReportColumn<T>) =>
    cn(column.num && "text-end tabular-nums", column.strong && "font-semibold");
  return (
    <>
      <ul className="divide-y sm:hidden print:hidden">
        {rows.map((row, i) => (
          <li key={rowKey(row, i)} className="space-y-1.5 py-3 text-sm first:pt-0 last:pb-0">
            <div className="font-medium">{first.cell(row)}</div>
            <dl className="space-y-1">
              {rest.map((column) => (
                <div key={column.label} className="flex items-center justify-between gap-3">
                  <dt className="text-xs text-muted-foreground">{column.label}</dt>
                  <dd className={cellClass(column)}>{column.cell(row)}</dd>
                </div>
              ))}
            </dl>
          </li>
        ))}
      </ul>
      <Table containerClassName="hidden sm:block print:block">
        <TableHeader>
          <TableRow>
            {columns.map((column) => (
              <TableHead key={column.label} className={cn(column.num && "text-end tabular-nums")}>
                {column.label}
              </TableHead>
            ))}
          </TableRow>
        </TableHeader>
        <TableBody>
          {rows.map((row, i) => (
            <TableRow key={rowKey(row, i)} className={ROW}>
              {columns.map((column, c) => (
                <TableCell
                  key={column.label}
                  className={cn(c === 0 && "font-medium", cellClass(column))}
                >
                  {column.cell(row)}
                </TableCell>
              ))}
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </>
  );
}

const ROW = "print:break-inside-avoid";

type PlanRow = ReportResponse["revenueByPlan"][number];
type MethodRow = ReportResponse["revenueByMethod"][number];
type TrainerRow = ReportResponse["trainers"][number];
type ExpenseRow = ReportResponse["expensesByCategory"][number];

function ExpensesByCategoryTable({ report }: { report: ReportResponse }) {
  const t = useTranslations("Reports.tables");
  const tEnums = useTranslations("Enums");
  const f = useFormat();
  const total = report.revenue.expenses;
  const columns: ReportColumn<ExpenseRow>[] = [
    {
      label: t("category"),
      cell: (row) => {
        const Icon = EXPENSE_CATEGORY_ICON[row.category];
        return (
          <span className="flex items-center gap-2">
            <Icon className="size-4 text-muted-foreground" aria-hidden />
            {tEnums(`ExpenseCategory.${row.category}`)}
          </span>
        );
      },
    },
    { label: t("expensesCount"), num: true, cell: (row) => f.number(row.count) },
    {
      label: t("share"),
      num: true,
      cell: (row) => f.percent(total > 0 ? Math.round((row.amount / total) * 100) : 0),
    },
    { label: t("spent"), num: true, strong: true, cell: (row) => f.money(row.amount) },
  ];
  return (
    <TableCard
      title={t("byCategory")}
      description={t("byCategoryDescription")}
      empty={report.expensesByCategory.length === 0}
      emptyText={t("byCategoryEmpty")}
      className={PRINT_BLOCK}
    >
      <ReportTable
        columns={columns}
        rows={report.expensesByCategory}
        rowKey={(row) => row.category}
      />
    </TableCard>
  );
}

function RevenueByPlanTable({ report }: { report: ReportResponse }) {
  const t = useTranslations("Reports.tables");
  const f = useFormat();
  const l = useLocalized();
  const columns: ReportColumn<PlanRow>[] = [
    {
      label: t("plan"),
      cell: (row) => <bdi>{l(row.planName, row.planNameAr) || row.planName}</bdi>,
    },
    { label: t("sold"), num: true, cell: (row) => f.number(row.sold) },
    { label: t("income"), num: true, cell: (row) => f.money(row.income) },
    { label: t("refunds"), num: true, cell: (row) => f.money(row.refunds) },
    { label: t("net"), num: true, strong: true, cell: (row) => f.money(row.net) },
  ];
  return (
    <TableCard
      title={t("byPlan")}
      empty={report.revenueByPlan.length === 0}
      emptyText={t("byPlanEmpty")}
      className={PRINT_BLOCK}
    >
      <ReportTable
        columns={columns}
        rows={report.revenueByPlan}
        rowKey={(row, i) => `${row.planName}-${i}`}
      />
    </TableCard>
  );
}

function RevenueByMethodTable({ report }: { report: ReportResponse }) {
  const t = useTranslations("Reports.tables");
  const f = useFormat();
  const labels = usePaymentLabels();
  const columns: ReportColumn<MethodRow>[] = [
    {
      label: t("method"),
      cell: (row) => {
        const Icon = PAYMENT_METHOD_ICON[row.method];
        return (
          <span className="flex items-center gap-2">
            <Icon className="size-4 text-muted-foreground" aria-hidden />
            {labels.method(row.method)}
          </span>
        );
      },
    },
    { label: t("payments"), num: true, cell: (row) => f.number(row.payments) },
    { label: t("income"), num: true, cell: (row) => f.money(row.income) },
    { label: t("refunds"), num: true, cell: (row) => f.money(row.refunds) },
    { label: t("net"), num: true, strong: true, cell: (row) => f.money(row.net) },
  ];
  return (
    <TableCard
      title={t("byMethod")}
      empty={report.revenueByMethod.length === 0}
      emptyText={t("byMethodEmpty")}
      className={PRINT_BLOCK}
    >
      <ReportTable columns={columns} rows={report.revenueByMethod} rowKey={(row) => row.method} />
    </TableCard>
  );
}

function TrainersTable({ report }: { report: ReportResponse }) {
  const t = useTranslations("Reports.tables");
  const f = useFormat();
  const columns: ReportColumn<TrainerRow>[] = [
    { label: t("trainer"), cell: (row) => <bdi>{row.trainerName}</bdi> },
    { label: t("classesTaught"), num: true, cell: (row) => f.number(row.classesTaught) },
    { label: t("bookings"), num: true, cell: (row) => f.number(row.bookings) },
    { label: t("attended"), num: true, cell: (row) => f.number(row.attended) },
    { label: t("noShows"), num: true, cell: (row) => f.number(row.noShows) },
    {
      label: t("rate"),
      num: true,
      strong: true,
      cell: (row) =>
        row.attendanceRate === null ? "—" : f.percent(Math.round(row.attendanceRate)),
    },
  ];
  return (
    <TableCard
      title={t("trainers")}
      description={t("trainersDescription")}
      empty={report.trainers.length === 0}
      emptyText={t("trainersEmpty")}
      // A long list may continue on the next page; its rows are never split.
      className="print:block print:overflow-visible"
    >
      <ReportTable
        columns={columns}
        rows={report.trainers}
        rowKey={(row) => String(row.trainerId)}
      />
    </TableCard>
  );
}

// ------------------------------------------------------------------------------------------
// Page
// ------------------------------------------------------------------------------------------

/** /dashboard/reports: one period's revenue, memberships, attendance and trainers, exportable and printable. */
export function ReportsAdmin() {
  const t = useTranslations("Reports");
  const f = useFormat();
  const gt = useGymTime();
  const now = useNow();
  const gymName = useGymName();
  const printing = usePrinting();
  const params = useListParams();

  const rawRange = params.string("range", DEFAULT_REPORT_RANGE);
  const range: ReportRange = isReportRange(rawRange) ? rawRange : DEFAULT_REPORT_RANGE;
  const customFrom = params.string("from");
  const customTo = params.string("to");
  const today = gt.today();
  const { period, problem } = resolveReportPeriod(range, customFrom, customTo, today);
  const report = useReport(period);

  // Plain "YYYY-MM-DD" days: noon gym time is that same calendar day, so f.date shows that day.
  const plainDate = (day: string) => f.date(gt.toUtc(day, "12:00"));
  const periodText = period
    ? period.from === period.to
      ? plainDate(period.from) // One day: "1 Dec 2026", not "1 Dec 2026 – 1 Dec 2026".
      : t("period", { from: plainDate(period.from), to: plainDate(period.to) })
    : null;

  const changeRange = (value: string) => {
    if (value === "custom") {
      // Start the custom range from the period on screen, so the dates aren't empty.
      params.set({ range: "custom", from: period?.from ?? null, to: period?.to ?? null });
    } else {
      params.set({ range: value === DEFAULT_REPORT_RANGE ? null : value, from: null, to: null });
    }
  };

  return (
    <div className="space-y-6 print:space-y-4 print:text-xs print:**:shadow-none">
      {/* Paper only: the gym, the title and the period on top of the first page. */}
      <div className="hidden border-b pb-3 print:block">
        <p className="text-sm text-muted-foreground">{gymName}</p>
        <h1 className="text-2xl font-bold">{t("title")}</h1>
        {periodText && <p className="text-sm">{periodText}</p>}
        {now && (
          <p className="text-xs text-muted-foreground">
            {t("printedOn", { date: f.dateTime(now) })}
          </p>
        )}
      </div>

      <div className="space-y-4 print:hidden">
        <PageHeader
          title={t("title")}
          description={periodText ? t("description", { period: periodText }) : t("intro")}
          actions={
            <>
              <ExportReportButton period={problem ? null : period} />
              <Button variant="outline" onClick={() => window.print()} disabled={!report.data}>
                <Printer /> {t("print")}
              </Button>
            </>
          }
        />

        <div className="flex flex-col gap-3 sm:flex-row sm:flex-wrap sm:items-center">
          <Select value={range} onValueChange={changeRange}>
            <SelectTrigger className="w-full sm:w-48" aria-label={t("periodLabel")}>
              <CalendarRange className="text-muted-foreground" />
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {REPORT_RANGES.map((value) => (
                <SelectItem key={value} value={value}>
                  {t(`ranges.${value}`)}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
          {range === "custom" && (
            <div className="flex items-center gap-2">
              <Input
                type="date"
                aria-label={t("from")}
                value={customFrom}
                max={customTo || undefined}
                onChange={(event) => params.set({ from: event.target.value || null })}
                className="w-40"
              />
              <span className="text-sm text-muted-foreground">{t("toSeparator")}</span>
              <Input
                type="date"
                aria-label={t("to")}
                value={customTo}
                min={customFrom || undefined}
                onChange={(event) => params.set({ to: event.target.value || null })}
                className="w-40"
              />
            </div>
          )}
          {range !== DEFAULT_REPORT_RANGE && (
            <Button variant="ghost" onClick={() => changeRange(DEFAULT_REPORT_RANGE)}>
              <RotateCcw /> {t("reset")}
            </Button>
          )}
        </div>
        {problem && problem !== "missing" && (
          <p className="text-sm text-destructive" role="alert">
            {t(`errors.${problem}`, { max: MAX_REPORT_DAYS })}
          </p>
        )}
      </div>

      {problem ? (
        <EmptyState
          icon={CalendarRange}
          title={t("pickTitle")}
          description={problem === "missing" ? t("errors.missing") : t("fixRange")}
        />
      ) : report.isPending ? (
        <KpiSkeleton />
      ) : report.isError ? (
        <QueryError
          title={t("loadError")}
          error={report.error}
          onRetry={() => void report.refetch()}
          retrying={report.isFetching}
        />
      ) : (
        <div
          className={cn(
            "space-y-6 transition-opacity print:space-y-4",
            report.isPlaceholderData && "opacity-50",
          )}
          aria-busy={report.isPlaceholderData}
        >
          <Kpis report={report.data} />
          <RevenueChartCard report={report.data} printing={printing} />
          <div className="grid gap-6 lg:grid-cols-2 print:grid-cols-1 print:gap-4">
            <RevenueByPlanTable report={report.data} />
            <RevenueByMethodTable report={report.data} />
          </div>
          <ExpensesByCategoryTable report={report.data} />
          <TrainersTable report={report.data} />
        </div>
      )}
    </div>
  );
}
