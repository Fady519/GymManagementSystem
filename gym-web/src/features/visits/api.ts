import { apiClient } from "@/lib/api-client";
import type { VisitsResponse } from "@/types";

/** Whose visits: one member (admin pages) or the logged-in member (/me). */
export type VisitsOwner = { memberId: number } | "me";

export type VisitsParams = { page: number; pageSize: number };

/**
 * GET /api/members/{id}/visits (admin) or GET /api/me/visits (member): the member's check-ins,
 * newest first, plus this month's count, the week streak, the total and the last visit.
 */
export async function getVisits(owner: VisitsOwner, params: VisitsParams): Promise<VisitsResponse> {
  const url = owner === "me" ? "/api/me/visits" : `/api/members/${owner.memberId}/visits`;
  const response = await apiClient.get<VisitsResponse>(url, { params });
  return response.data;
}
