"use client";

import { useState } from "react";
import dynamic from "next/dynamic";
import {
  Ban,
  CalendarRange,
  ClipboardList,
  CreditCard,
  FileSpreadsheet,
  Loader2,
  Percent,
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

/** The 12 key numbers, grouped: revenue, memberships, attendance. */
function Kpis({ report }: { report: ReportResponse }) {
  const t = useTranslations("Reports.kpi");
  const f = useFormat();
  const { revenue, memberships, attendance } = report;
  const rate = attendance.attendanceRate;

  return (
    <div className="space-y-6 print:space-y-3">
      <section className="space-y-3 print:break-inside-avoid">
        <SectionTitle>{t("revenueTitle")}</SectionTitle>
        <div className={KPI_GRID}>
          <StatCard
            icon={Wallet}
            label={t("net")}
            value={f.money(revenue.net)}
            hint={t("netHint")}
          />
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
      <span className="size-2.5 rounded-[3px]" style={{ background: color }} />
      {label}
    </span>
  );
}

function RevenueChartCard({ report, printing }: { report: ReportResponse; printing: boolean }) {
  const t = useTranslations("Reports.chart");
  const monthly = daysInclusive(report.from, report.to) > DAILY_CHART_MAX_DAYS;
  const empty = report.revenueByDay.every((d) => d.income === 0 && d.refunds === 0);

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

const NUM = "text-end tabular-nums";
const ROW = "print:break-inside-avoid";

function RevenueByPlanTable({ report }: { report: ReportResponse }) {
  const t = useTranslations("Reports.tables");
  const f = useFormat();
  const l = useLocalized();
  return (
    <TableCard
      title={t("byPlan")}
      empty={report.revenueByPlan.length === 0}
      emptyText={t("byPlanEmpty")}
      className={PRINT_BLOCK}
    >
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>{t("plan")}</TableHead>
            <TableHead className={NUM}>{t("sold")}</TableHead>
            <TableHead className={NUM}>{t("income")}</TableHead>
            <TableHead className={NUM}>{t("refunds")}</TableHead>
            <TableHead className={NUM}>{t("net")}</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {report.revenueByPlan.map((row, i) => (
            <TableRow key={`${row.planName}-${i}`} className={ROW}>
              <TableCell className="font-medium">
                <bdi>{l(row.planName, row.planNameAr) || row.planName}</bdi>
              </TableCell>
              <TableCell className={NUM}>{f.number(row.sold)}</TableCell>
              <TableCell className={NUM}>{f.money(row.income)}</TableCell>
              <TableCell className={NUM}>{f.money(row.refunds)}</TableCell>
              <TableCell className={cn(NUM, "font-semibold")}>{f.money(row.net)}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableCard>
  );
}

function RevenueByMethodTable({ report }: { report: ReportResponse }) {
  const t = useTranslations("Reports.tables");
  const f = useFormat();
  const labels = usePaymentLabels();
  return (
    <TableCard
      title={t("byMethod")}
      empty={report.revenueByMethod.length === 0}
      emptyText={t("byMethodEmpty")}
      className={PRINT_BLOCK}
    >
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>{t("method")}</TableHead>
            <TableHead className={NUM}>{t("payments")}</TableHead>
            <TableHead className={NUM}>{t("income")}</TableHead>
            <TableHead className={NUM}>{t("refunds")}</TableHead>
            <TableHead className={NUM}>{t("net")}</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {report.revenueByMethod.map((row) => {
            const Icon = PAYMENT_METHOD_ICON[row.method];
            return (
              <TableRow key={row.method} className={ROW}>
                <TableCell className="font-medium">
                  <span className="flex items-center gap-2">
                    <Icon className="size-4 text-muted-foreground" aria-hidden />
                    {labels.method(row.method)}
                  </span>
                </TableCell>
                <TableCell className={NUM}>{f.number(row.payments)}</TableCell>
                <TableCell className={NUM}>{f.money(row.income)}</TableCell>
                <TableCell className={NUM}>{f.money(row.refunds)}</TableCell>
                <TableCell className={cn(NUM, "font-semibold")}>{f.money(row.net)}</TableCell>
              </TableRow>
            );
          })}
        </TableBody>
      </Table>
    </TableCard>
  );
}

function TrainersTable({ report }: { report: ReportResponse }) {
  const t = useTranslations("Reports.tables");
  const f = useFormat();
  return (
    <TableCard
      title={t("trainers")}
      description={t("trainersDescription")}
      empty={report.trainers.length === 0}
      emptyText={t("trainersEmpty")}
      // A long list may continue on the next page; its rows are never split.
      className="print:block print:overflow-visible"
    >
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>{t("trainer")}</TableHead>
            <TableHead className={NUM}>{t("classesTaught")}</TableHead>
            <TableHead className={NUM}>{t("bookings")}</TableHead>
            <TableHead className={NUM}>{t("attended")}</TableHead>
            <TableHead className={NUM}>{t("noShows")}</TableHead>
            <TableHead className={NUM}>{t("rate")}</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {report.trainers.map((row) => (
            <TableRow key={row.trainerId} className={ROW}>
              <TableCell className="font-medium">
                <bdi>{row.trainerName}</bdi>
              </TableCell>
              <TableCell className={NUM}>{f.number(row.classesTaught)}</TableCell>
              <TableCell className={NUM}>{f.number(row.bookings)}</TableCell>
              <TableCell className={NUM}>{f.number(row.attended)}</TableCell>
              <TableCell className={NUM}>{f.number(row.noShows)}</TableCell>
              <TableCell className={cn(NUM, "font-semibold")}>
                {row.attendanceRate === null ? "—" : f.percent(Math.round(row.attendanceRate))}
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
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
    ? t("period", { from: plainDate(period.from), to: plainDate(period.to) })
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
          <TrainersTable report={report.data} />
        </div>
      )}
    </div>
  );
}
