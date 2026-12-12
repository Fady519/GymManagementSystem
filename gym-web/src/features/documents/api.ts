import { apiClient } from "@/lib/api-client";
import type { MembershipCardResponse, ReceiptResponse } from "@/types";

/** GET /api/members/{id}/card (admin): what the printable membership card shows. */
export async function getMemberCard(memberId: number): Promise<MembershipCardResponse> {
  const response = await apiClient.get<MembershipCardResponse>(`/api/members/${memberId}/card`);
  return response.data;
}

/** GET /api/me/card (member): the logged-in member's own card. */
export async function getMyCard(): Promise<MembershipCardResponse> {
  const response = await apiClient.get<MembershipCardResponse>("/api/me/card");
  return response.data;
}

/** GET /api/payments/{id}/receipt (admin): the printable receipt of one payment. */
export async function getPaymentReceipt(paymentId: number): Promise<ReceiptResponse> {
  const response = await apiClient.get<ReceiptResponse>(`/api/payments/${paymentId}/receipt`);
  return response.data;
}

/** GET /api/me/payments/{id}/receipt (member): a receipt of one of the member's own payments. */
export async function getMyPaymentReceipt(paymentId: number): Promise<ReceiptResponse> {
  const response = await apiClient.get<ReceiptResponse>(`/api/me/payments/${paymentId}/receipt`);
  return response.data;
}
