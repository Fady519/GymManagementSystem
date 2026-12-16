import { keepPreviousData, useQuery } from "@tanstack/react-query";
import {
  getAuditLogFilters,
  getAuditLogs,
  type AuditLogListParams,
} from "@/features/audit-log/api";

export const auditLogKeys = {
  all: ["audit-logs"] as const,
  list: (params: AuditLogListParams) => [...auditLogKeys.all, "list", params] as const,
  filters: () => [...auditLogKeys.all, "filters"] as const,
};

/** `enabled` is false for anyone who is not the Super admin, so the page never calls an endpoint that answers 403. */
export function useAuditLogs(params: AuditLogListParams, enabled: boolean) {
  return useQuery({
    queryKey: auditLogKeys.list(params),
    queryFn: () => getAuditLogs(params),
    enabled,
    placeholderData: keepPreviousData,
  });
}

/** The list of actions never changes while the app runs. */
export function useAuditLogFilters(enabled: boolean) {
  return useQuery({
    queryKey: auditLogKeys.filters(),
    queryFn: getAuditLogFilters,
    enabled,
    staleTime: Infinity,
  });
}
