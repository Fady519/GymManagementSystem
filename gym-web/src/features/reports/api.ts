import { apiClient } from "@/lib/api-client";
import type { ReportResponse } from "@/types";

/** Gym-local days "YYYY-MM-DD", both inclusive, at most 366 days apart. */
export type ReportPeriod = { from: string; to: string };

/**
 * GET /api/reports: revenue (by day / plan / method), membership activity, attendance and
 * the per-trainer report for a period (Admin / SuperAdmin only).
 */
export async function getReport(period: ReportPeriod): Promise<ReportResponse> {
  const response = await apiClient.get<ReportResponse>("/api/reports", {
    params: { from: period.from, to: period.to },
  });
  return response.data;
}
