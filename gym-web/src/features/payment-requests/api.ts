import { apiClient } from "@/lib/api-client";
import type {
  ManualPaymentMethod,
  OnlineCheckoutResponse,
  PaymentOptionsResponse,
  PaymentRequestCountsResponse,
  PaymentRequestResponse,
  PaymentRequestResponsePagedResult,
  PaymentRequestStatus,
  StartOnlinePaymentRequest,
} from "@/features/payment-requests/types";

// ---------------------------------------------------------------------------------------------
// Member (self-service). The member always comes from the access token (no id in the URL).
// ---------------------------------------------------------------------------------------------

/** GET /api/me/payment-options: the gym's payment details, the plans, and any open request. */
export async function getMyPaymentOptions(): Promise<PaymentOptionsResponse> {
  const response = await apiClient.get<PaymentOptionsResponse>("/api/me/payment-options");
  return response.data;
}

/** GET /api/me/payment-requests: my requests, newest first. */
export async function getMyPaymentRequests(): Promise<PaymentRequestResponse[]> {
  const response = await apiClient.get<PaymentRequestResponse[]>("/api/me/payment-requests");
  return response.data;
}

export type NewPaymentRequest = {
  planId: number;
  method: ManualPaymentMethod;
  reference: string;
  note: string | null;
  proof: File | null;
  /** "YYYY-MM-DD" (gym-local), or null to start on the day it's approved. */
  startDate: string | null;
};

/**
 * POST /api/me/payment-requests as multipart/form-data (planId, method, reference, note, proof,
 * startDate). We don't set Content-Type: the browser adds it with the multipart boundary.
 */
export async function createMyPaymentRequest(
  body: NewPaymentRequest,
): Promise<PaymentRequestResponse> {
  const form = new FormData();
  form.append("planId", String(body.planId));
  form.append("method", body.method);
  form.append("reference", body.reference);
  if (body.note) form.append("note", body.note);
  if (body.proof) form.append("proof", body.proof);
  if (body.startDate) form.append("startDate", body.startDate);
  const response = await apiClient.post<PaymentRequestResponse>("/api/me/payment-requests", form);
  return response.data;
}

/**
 * POST /api/me/payment-requests/online?lang=: starts a card payment; the browser goes to checkoutUrl.
 * The start date is stored with the request (the gateway's confirmation uses that one).
 */
export async function startOnlinePayment(
  planId: number,
  startDate: string | null,
  lang: "en" | "ar",
): Promise<OnlineCheckoutResponse> {
  const response = await apiClient.post<OnlineCheckoutResponse>(
    "/api/me/payment-requests/online",
    { planId, startDate } satisfies StartOnlinePaymentRequest,
    { params: { lang } },
  );
  return response.data;
}

/** POST /api/me/payment-requests/{id}/cancel (204). */
export async function cancelMyPaymentRequest(id: number): Promise<void> {
  await apiClient.post(`/api/me/payment-requests/${id}/cancel`);
}

/** GET /api/me/payment-requests/{id}/proof: my screenshot, as a Blob (the endpoint needs the token). */
export async function getMyPaymentProof(id: number): Promise<Blob> {
  const response = await apiClient.get<Blob>(`/api/me/payment-requests/${id}/proof`, {
    responseType: "blob",
  });
  return response.data;
}

/** POST /api/payments/gateway/fake/complete: the test payment page's "pay" / "fail" buttons. */
export async function completeFakePayment(
  reference: string,
  success: boolean,
): Promise<PaymentRequestResponse> {
  const response = await apiClient.post<PaymentRequestResponse>(
    "/api/payments/gateway/fake/complete",
    { reference, success },
  );
  return response.data;
}

// ---------------------------------------------------------------------------------------------
// Staff inbox (admin)
// ---------------------------------------------------------------------------------------------

export type PaymentRequestListParams = {
  status: PaymentRequestStatus | null;
  search: string;
  page: number;
  pageSize: number;
};

/** GET /api/payment-requests (admin): newest first. */
export async function getPaymentRequests(
  params: PaymentRequestListParams,
): Promise<PaymentRequestResponsePagedResult> {
  const response = await apiClient.get<PaymentRequestResponsePagedResult>("/api/payment-requests", {
    params: {
      status: params.status ?? undefined,
      search: params.search || undefined,
      page: params.page,
      pageSize: params.pageSize,
    },
  });
  return response.data;
}

/** GET /api/payment-requests/counts (admin): how many wait for review / for an online payment. */
export async function getPaymentRequestCounts(): Promise<PaymentRequestCountsResponse> {
  const response = await apiClient.get<PaymentRequestCountsResponse>(
    "/api/payment-requests/counts",
  );
  return response.data;
}

/** GET /api/payment-requests/{id}/proof (admin): the member's screenshot, as a Blob. */
export async function getPaymentProof(id: number): Promise<Blob> {
  const response = await apiClient.get<Blob>(`/api/payment-requests/${id}/proof`, {
    responseType: "blob",
  });
  return response.data;
}

/** POST /api/payment-requests/{id}/approve (admin): creates the membership and the payment. */
export async function approvePaymentRequest(
  id: number,
  note: string | null,
): Promise<PaymentRequestResponse> {
  const response = await apiClient.post<PaymentRequestResponse>(
    `/api/payment-requests/${id}/approve`,
    { note },
  );
  return response.data;
}

/** POST /api/payment-requests/{id}/reject (admin): the reason is shown to the member. */
export async function rejectPaymentRequest(
  id: number,
  reason: string,
): Promise<PaymentRequestResponse> {
  const response = await apiClient.post<PaymentRequestResponse>(
    `/api/payment-requests/${id}/reject`,
    { reason },
  );
  return response.data;
}
