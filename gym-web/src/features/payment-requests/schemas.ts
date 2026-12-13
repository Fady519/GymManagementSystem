import type { useTranslations } from "next-intl";
import { z } from "zod";

/** The "PayForPlan.form" messages (labels and the form's own error texts). */
export type PayForPlanFormText = ReturnType<typeof useTranslations<"PayForPlan.form">>;

// Same limits as the API (PaymentRequest validator).
export const REFERENCE_MIN = 4;
export const REFERENCE_MAX = 100;
export const NOTE_MAX = 500;
export const REJECT_REASON_MAX = 500;
export const PROOF_TYPES = ["image/jpeg", "image/png", "image/webp"];
export const PROOF_MAX_BYTES = 5 * 1024 * 1024;

/** The transfer form on /me/pay. The screenshot is kept outside the form (it's a File). */
export function paymentRequestSchema(t: PayForPlanFormText) {
  return z.object({
    reference: z
      .string()
      .trim()
      .min(1, t("referenceRequired"))
      .min(REFERENCE_MIN, t("referenceShort", { min: REFERENCE_MIN }))
      .max(REFERENCE_MAX, t("referenceLong", { max: REFERENCE_MAX })),
    note: z
      .string()
      .trim()
      .max(NOTE_MAX, t("noteLong", { max: NOTE_MAX })),
  });
}
export type PaymentRequestValues = z.infer<ReturnType<typeof paymentRequestSchema>>;

/** The screenshot problems we can see before uploading (keys of PayForPlan.form). */
export type ProofProblem = "proofType" | "proofSize";

/** Same rules as the API (checked again there by reading the file's bytes). */
export function proofProblem(file: File): ProofProblem | null {
  if (!PROOF_TYPES.includes(file.type)) return "proofType";
  if (file.size > PROOF_MAX_BYTES) return "proofSize";
  return null;
}
