import { apiClient } from "@/lib/api-client";
import type { AuditLogFiltersResponse, AuditLogResponsePagedResult } from "@/types";

/** Filters of the audit log, with the API's parameter names (from/to are UTC, `to` exclusive). */
export type AuditLogFilters = {
  from: string | null;
  to: string | null;
  action: string | null;
  entityType: string | null;
  entityId: string | null;
  actor: string;
  search: string;
};

export type AuditLogListParams = AuditLogFilters & { page: number; pageSize: number };

/** Drops empty values so the API uses its defaults for them. */
export function auditLogQuery(filters: AuditLogFilters): Record<string, string> {
  const query: Record<string, string> = {};
  for (const [key, value] of Object.entries(filters)) {
    if (value !== null && value !== undefined && value !== "") query[key] = String(value);
  }
  return query;
}

/** GET /api/audit-logs (Super admin only): sensitive staff actions, newest first. */
export async function getAuditLogs(params: AuditLogListParams): Promise<AuditLogResponsePagedResult> {
  const { page, pageSize, ...filters } = params;
  const response = await apiClient.get<AuditLogResponsePagedResult>("/api/audit-logs", {
    params: { ...auditLogQuery(filters), page, pageSize },
  });
  return response.data;
}

/** GET /api/audit-logs/actions: the action names and record types the filters offer. */
export async function getAuditLogFilters(): Promise<AuditLogFiltersResponse> {
  const response = await apiClient.get<AuditLogFiltersResponse>("/api/audit-logs/actions");
  return response.data;
}
