import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { getReport, type ReportPeriod } from "@/features/reports/api";

export const reportKeys = {
  all: ["reports"] as const,
  report: (period: ReportPeriod) => [...reportKeys.all, period] as const,
};

/**
 * The report for a period. `null` (an invalid custom range) doesn't call the API.
 * The previous report stays on screen (faded) while a new period loads.
 */
export function useReport(period: ReportPeriod | null) {
  return useQuery({
    queryKey: reportKeys.report(period ?? { from: "", to: "" }),
    queryFn: () => getReport(period!),
    enabled: period !== null,
    placeholderData: keepPreviousData,
  });
}
