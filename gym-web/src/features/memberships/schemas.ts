import type { useTranslations } from "next-intl";
import { z } from "zod";
import type { BusinessRulesDto } from "@/types";

export type MembershipErrorText = ReturnType<typeof useTranslations<"Memberships.errors">>;

/**
 * The freeze limits are the gym's business rules from the settings (useGymRules()):
 * minFreezeDays / maxFreezeDays for one freeze, maxTotalFreezeDays for all freezes of one membership.
 * The API checks them too.
 */
export type FreezeRules = Pick<
  BusinessRulesDto,
  "minFreezeDays" | "maxFreezeDays" | "maxTotalFreezeDays"
>;

const NOTES_MAX = 500;
const REASON_MAX = 200;
export const REFERENCE_MAX = 100;
const PAYMENT_METHODS = [
  "Cash",
  "Card",
  "InstaPay",
  "MobileWallet",
  "BankTransfer",
  "Online",
] as const;

/** Optional transfer / transaction number of a payment (or refund). */
const reference = (t: MembershipErrorText) =>
  z
    .string()
    .trim()
    .max(REFERENCE_MAX, t("referenceMax", { max: REFERENCE_MAX }));

/** A money amount typed in a box: up to 2 decimals. */
const MONEY = /^\d+(\.\d{1,2})?$/;

/**
 * "Paid now" when selling or renewing: empty = the full price. Less leaves the rest due on the
 * membership (collected later); more than the price is checked in the form (it needs the plan).
 */
const amountPaid = (t: MembershipErrorText) =>
  z
    .string()
    .trim()
    .refine((v) => v === "" || MONEY.test(v), t("amountFormat"));

/** The amount for the API: null = the full price. */
export const amountPaidForApi = (value: string) => (value.trim() === "" ? null : Number(value));

/** How they paid + an optional reference and note: the same in the sell and renew forms. */
function paymentFields(t: MembershipErrorText) {
  return {
    amountPaid: amountPaid(t),
    paymentMethod: z.enum(PAYMENT_METHODS, t("paymentMethod")),
    reference: reference(t),
    notes: z
      .string()
      .trim()
      .max(NOTES_MAX, t("notesMax", { max: NOTES_MAX })),
  };
}

const reason = (t: MembershipErrorText) =>
  z
    .string()
    .trim()
    .max(REASON_MAX, t("reasonMax", { max: REASON_MAX }));

/**
 * Mirrors CreateMembershipRequestValidator.cs. Pass the "Memberships.errors" translator so the
 * messages are in the UI language, and the start date rule (startDateSchema() with the gym's window).
 */
export function sellSchema(
  t: MembershipErrorText,
  startDate: z.ZodType<string, string> = z.string(),
) {
  return z.object({
    memberId: z
      .number({ error: t("member") })
      .int()
      .positive(t("member")),
    planId: z.string().min(1, t("plan")),
    startDate,
    ...paymentFields(t),
  });
}
export type SellValues = z.infer<ReturnType<typeof sellSchema>>;

/** Mirrors RenewMembershipRequestValidator.cs */
export function renewSchema(
  t: MembershipErrorText,
  startDate: z.ZodType<string, string> = z.string(),
) {
  return z.object({
    planId: z.string().min(1, t("plan")),
    startDate,
    ...paymentFields(t),
  });
}
export type RenewValues = z.infer<ReturnType<typeof renewSchema>>;

/** Mirrors CollectPaymentRequestValidator.cs: more than 0 and at most what is still due. */
export function collectSchema(t: MembershipErrorText, due: number, dueText: string) {
  return z.object({
    amount: z
      .string()
      .trim()
      .min(1, t("amountRequired"))
      .refine((v) => MONEY.test(v) && Number(v) > 0, t("amountFormat"))
      .refine((v) => Number(v) <= due, t("collectTooHigh", { amount: dueText })),
    paymentMethod: z.enum(PAYMENT_METHODS, t("paymentMethod")),
    reference: reference(t),
    notes: z
      .string()
      .trim()
      .max(NOTES_MAX, t("notesMax", { max: NOTES_MAX })),
  });
}
export type CollectValues = z.infer<ReturnType<typeof collectSchema>>;

/** Days left in the freeze allowance of a membership. */
export function freezeAllowance(totalFrozenDays: number, rules: FreezeRules): number {
  return Math.max(0, rules.maxTotalFreezeDays - totalFrozenDays);
}

/** The longest freeze this membership can get now: one freeze's limit, or what's left of the allowance. */
export function freezeMaxDays(totalFrozenDays: number, rules: FreezeRules): number {
  return Math.min(rules.maxFreezeDays, freezeAllowance(totalFrozenDays, rules));
}

/**
 * Mirrors FreezeMembershipRequestValidator.cs with the gym's rules, limited by what's left of the
 * allowance (maxDays, see freezeMaxDays()).
 */
export function freezeSchema(t: MembershipErrorText, rules: FreezeRules, maxDays: number) {
  const minDays = rules.minFreezeDays;
  const range = t("daysRange", { min: minDays, max: maxDays });
  return z.object({
    days: z
      .string()
      .trim()
      .min(1, t("daysRequired"))
      .refine((v) => /^\d+$/.test(v), t("daysWhole"))
      .refine((v) => Number(v) >= minDays && Number(v) <= maxDays, range),
    reason: reason(t),
  });
}
export type FreezeValues = z.infer<ReturnType<typeof freezeSchema>>;

/**
 * Mirrors CancelMembershipRequestValidator.cs: a refund needs a method and can't be more than
 * was paid (the price minus what is still due). `paidText` is that amount already formatted for
 * the message (e.g. "EGP 1,200").
 */
export function cancelMembershipSchema(
  t: MembershipErrorText,
  pricePaid: number,
  paidText: string,
) {
  return z
    .object({
      refundAmount: z
        .string()
        .trim()
        .refine((v) => v === "" || /^\d+(\.\d{1,2})?$/.test(v), t("refundFormat"))
        .refine(
          (v) => v === "" || Number(v) <= pricePaid,
          t("refundTooHigh", { amount: paidText }),
        ),
      refundMethod: z.string(),
      refundReference: reference(t),
      reason: reason(t),
    })
    .superRefine((values, ctx) => {
      if (Number(values.refundAmount) > 0 && !values.refundMethod) {
        ctx.addIssue({ code: "custom", path: ["refundMethod"], message: t("refundMethod") });
      }
    });
}
export type CancelMembershipValues = z.infer<ReturnType<typeof cancelMembershipSchema>>;
