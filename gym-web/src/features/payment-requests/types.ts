import type { components } from "@/types/api";

type Schemas = components["schemas"];

/** One self-service payment request (a member's transfer waiting for review, or an online payment). */
export type PaymentRequestResponse = Schemas["PaymentRequestResponse"];
export type PaymentRequestStatus = Schemas["PaymentRequestStatus"];
export type PaymentRequestResponsePagedResult = Schemas["PaymentRequestResponsePagedResult"];
export type PaymentRequestCountsResponse = Schemas["PaymentRequestCountsResponse"];
export type PayablePlan = Schemas["PayablePlan"];
export type OnlineCheckoutResponse = Schemas["OnlineCheckoutResponse"];
export type StartOnlinePaymentRequest = Schemas["StartOnlinePaymentRequest"];

/**
 * GET /api/me/payment-options. The generator drops "| null" on properties that point to another
 * schema, but the API sends `openRequest: null` when the member has nothing open.
 */
export type PaymentOptionsResponse = Omit<Schemas["PaymentOptionsResponse"], "openRequest"> & {
  openRequest: PaymentRequestResponse | null;
};

/** The methods a member can pay by manual transfer (the online one has its own endpoint). */
export type ManualPaymentMethod = "InstaPay" | "MobileWallet" | "BankTransfer";
export const MANUAL_METHODS: readonly ManualPaymentMethod[] = [
  "InstaPay",
  "MobileWallet",
  "BankTransfer",
];

/** Every request status, in the order the staff tabs and filters show them. */
export const PAYMENT_REQUEST_STATUSES: readonly PaymentRequestStatus[] = [
  "PendingReview",
  "AwaitingPayment",
  "Approved",
  "Rejected",
  "Cancelled",
  "Failed",
];
