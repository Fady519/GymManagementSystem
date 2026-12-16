import { ApiError } from "@/lib/api-error";

/**
 * The API error codes of the member payment pages and their friendly message
 * (keys of the "PayForPlan.errors" messages).
 */
const MEMBER_ERROR_KEYS = {
  "PaymentRequest.MethodNotAvailable": "methodNotAvailable",
  "PaymentRequest.AlreadyOpen": "alreadyOpen",
  "PaymentRequest.HasActiveMembership": "hasActiveMembership",
  "PaymentRequest.OnlineNotAvailable": "onlineNotAvailable",
  "PaymentRequest.NotFound": "notFound",
  "PaymentRequest.CannotCancel": "cannotCancel",
  "PaymentRequest.GatewayFailed": "gatewayFailed",
  "PaymentRequest.NoProof": "noProof",
  "Plan.NotFound": "planNotFound",
  "File.NotAnImage": "proofType",
  "File.TooLarge": "proofSize",
  "Membership.StartDateInPast": "startDateInPast",
  "Membership.StartDateTooLate": "startDateTooLate",
} as const;

export type MemberErrorKey = (typeof MEMBER_ERROR_KEYS)[keyof typeof MEMBER_ERROR_KEYS];

/** The PayForPlan.errors key for a failed request, or null when it isn't one we explain ourselves. */
export function memberErrorKey(error: unknown): MemberErrorKey | null {
  if (!(error instanceof ApiError) || !error.code) return null;
  return (MEMBER_ERROR_KEYS as Record<string, MemberErrorKey>)[error.code] ?? null;
}

/**
 * The staff review error codes (keys of "PaymentRequests.review.errors"). They all mean the
 * request changed in the meantime, so the inbox is refreshed after showing them.
 */
const REVIEW_ERROR_KEYS = {
  "PaymentRequest.AlreadyReviewed": "alreadyReviewed",
  "PaymentRequest.NotPendingReview": "notPendingReview",
  "PaymentRequest.HasActiveMembership": "hasActiveMembership",
  "PaymentRequest.NotFound": "notFound",
} as const;

export type ReviewErrorKey = (typeof REVIEW_ERROR_KEYS)[keyof typeof REVIEW_ERROR_KEYS];

export function reviewErrorKey(error: unknown): ReviewErrorKey | null {
  if (!(error instanceof ApiError) || !error.code) return null;
  return (REVIEW_ERROR_KEYS as Record<string, ReviewErrorKey>)[error.code] ?? null;
}
