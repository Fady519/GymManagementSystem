"use client";

/**
 * The reports page chart (Recharts), loaded through next/dynamic like the dashboard charts, so the
 * chart library is downloaded after the page shows. Same look and RTL rules as
 * features/dashboard/components/charts.tsx: the SVG is drawn in an LTR box, time runs right-to-left
 * in Arabic (`reversed` X axis) and the value axis sits on the right.
 *
 * Printing: a ResponsiveContainer doesn't resize reliably when the browser lays the page out for
 * paper, so while printing (`printing`) the chart is drawn at a fixed width that fits A4 portrait.
 */

import { useTranslations } from "next-intl";
import {
  Area,
  AreaChart,
  CartesianGrid,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import { useFormat } from "@/hooks/use-format";
import { DAILY_CHART_MAX_DAYS } from "@/features/reports/range";
import { intlLocale } from "@/lib/format";
import type { RevenueByDay } from "@/types";

/** A4 portrait minus the margins, in CSS pixels (~180 mm). */
const PRINT_WIDTH = 680;
const PRINT_HEIGHT = 240;

const AXIS_TICK = { fill: "var(--muted-foreground)", fontSize: 12 };

type Row = RevenueByDay & { label: string; title: string };

/** "2026-10-01" -> a Date at noon UTC, formatted in UTC: always that same calendar day. */
function plain(date: string) {
  const [y, m, d] = date.split("-").map(Number);
  return new Date(Date.UTC(y, m - 1, d || 1, 12));
}

/** Income, refunds, net, expenses and profit per day; summed per month for long periods. */
function toRows(data: RevenueByDay[], f: ReturnType<typeof useFormat>): Row[] {
  const locale = intlLocale(f.locale);
  if (data.length <= DAILY_CHART_MAX_DAYS) {
    return data.map((d) => ({
      ...d,
      label: f.dayMonth(plain(d.day)),
      title: f.date(plain(d.day)),
    }));
  }
  const short = new Intl.DateTimeFormat(locale, {
    month: "short",
    year: "2-digit",
    timeZone: "UTC",
  });
  const long = new Intl.DateTimeFormat(locale, {
    month: "long",
    year: "numeric",
    timeZone: "UTC",
  });
  const months = new Map<string, Row>();
  for (const d of data) {
    const key = `${d.day.slice(0, 7)}-01`;
    const row = months.get(key) ?? {
      day: key,
      income: 0,
      refunds: 0,
      net: 0,
      expenses: 0,
      profit: 0,
      label: short.format(plain(key)),
      title: long.format(plain(key)),
    };
    row.income += d.income;
    row.refunds += d.refunds;
    row.net += d.net;
    row.expenses += d.expenses;
    row.profit += d.profit;
    months.set(key, row);
  }
  return [...months.values()];
}

export function ReportRevenueChart({
  data,
  printing,
}: {
  data: RevenueByDay[];
  printing: boolean;
}) {
  const t = useTranslations("Reports.chart");
  const f = useFormat();
  const rtl = f.locale === "ar";
  const rows = toRows(data, f);
  const compact = new Intl.NumberFormat(intlLocale(f.locale), {
    notation: "compact",
    maximumFractionDigits: 1,
  });

  const chart = (
    <AreaChart
      data={rows}
      margin={{ top: 8, right: rtl ? 0 : 8, left: rtl ? 8 : 0, bottom: 0 }}
      {...(printing ? { width: PRINT_WIDTH, height: PRINT_HEIGHT } : {})}
    >
      <defs>
        <linearGradient id="report-income" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="var(--chart-1)" stopOpacity={0.5} />
          <stop offset="100%" stopColor="var(--chart-1)" stopOpacity={0.03} />
        </linearGradient>
        <linearGradient id="report-refunds" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="var(--destructive)" stopOpacity={0.25} />
          <stop offset="100%" stopColor="var(--destructive)" stopOpacity={0.02} />
        </linearGradient>
        <linearGradient id="report-expenses" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="var(--warning)" stopOpacity={0.3} />
          <stop offset="100%" stopColor="var(--warning)" stopOpacity={0.02} />
        </linearGradient>
      </defs>
      <CartesianGrid vertical={false} stroke="var(--border)" strokeDasharray="3 3" />
      <XAxis
        dataKey="label"
        reversed={rtl}
        tick={AXIS_TICK}
        tickLine={false}
        axisLine={false}
        tickMargin={8}
        minTickGap={24}
      />
      <YAxis
        orientation={rtl ? "right" : "left"}
        tick={AXIS_TICK}
        tickLine={false}
        axisLine={false}
        width={rtl ? 60 : 48}
        tickFormatter={(v: number) => compact.format(v)}
      />
      <Tooltip
        cursor={{ stroke: "var(--muted-foreground)", strokeDasharray: "4 4" }}
        content={({ active, payload }) => {
          const row =
            active && payload?.length ? (payload[0].payload as Row | undefined) : undefined;
          if (!row) return null;
          const lines = [
            { label: t("income"), value: f.money(row.income), color: "var(--chart-1)" },
            { label: t("refunds"), value: f.money(row.refunds), color: "var(--destructive)" },
            { label: t("net"), value: f.money(row.net), color: "var(--foreground)" },
            { label: t("expenses"), value: f.money(row.expenses), color: "var(--warning)" },
            { label: t("profit"), value: f.money(row.profit), color: "var(--success)" },
          ];
          return (
            <div
              dir={rtl ? "rtl" : "ltr"}
              className="min-w-40 rounded-lg border bg-popover px-3 py-2 text-start text-xs text-popover-foreground shadow-lg"
            >
              <p className="mb-1.5 font-semibold">{row.title}</p>
              <ul className="space-y-1">
                {lines.map((line) => (
                  <li key={line.label} className="flex items-center justify-between gap-4">
                    <span className="flex items-center gap-1.5 text-muted-foreground">
                      <span className="size-2.5 rounded-[3px]" style={{ background: line.color }} />
                      {line.label}
                    </span>
                    <span className="font-semibold tabular-nums">{line.value}</span>
                  </li>
                ))}
              </ul>
            </div>
          );
        }}
      />
      <Area
        type="monotone"
        dataKey="income"
        name={t("income")}
        stroke="var(--chart-1)"
        strokeWidth={2.5}
        fill="url(#report-income)"
        activeDot={{ r: 5 }}
        isAnimationActive={!printing}
      />
      <Area
        type="monotone"
        dataKey="refunds"
        name={t("refunds")}
        stroke="var(--destructive)"
        strokeWidth={2}
        fill="url(#report-refunds)"
        activeDot={{ r: 4 }}
        isAnimationActive={!printing}
      />
      <Area
        type="monotone"
        dataKey="expenses"
        name={t("expenses")}
        stroke="var(--warning)"
        strokeWidth={2}
        fill="url(#report-expenses)"
        activeDot={{ r: 4 }}
        isAnimationActive={!printing}
      />
    </AreaChart>
  );

  return (
    <div dir="ltr">
      {printing ? (
        chart
      ) : (
        <ResponsiveContainer width="100%" height={280}>
          {chart}
        </ResponsiveContainer>
      )}
    </div>
  );
}
