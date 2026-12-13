import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { useTranslations } from "next-intl";
import { z } from "zod";
import { myPaymentRequestKeys } from "@/features/payment-requests/queries";
import { apiClient } from "@/lib/api-client";
import type { components } from "@/types/api";

/**
 * The self-service payment details (admin): which transfer methods members may use on the
 * "Pay for a plan" page and where they send the money. GET/PUT /api/settings/payments.
 */
export type PaymentSettingsDto = components["schemas"]["PaymentSettingsDto"];

// Same limits as the API validator.
export const INSTAPAY_ADDRESS_MAX = 100;
export const WALLET_NUMBERS_MAX = 300;
export const BANK_DETAILS_MAX = 500;
export const PAYMENT_NOTES_MAX = 500;

// ---------- API ----------

export async function getPaymentSettings(): Promise<PaymentSettingsDto> {
  const response = await apiClient.get<PaymentSettingsDto>("/api/settings/payments");
  return response.data;
}

/** PUT /api/settings/payments: 400 Validation.Failed when a method is on without its details. */
export async function updatePaymentSettings(body: PaymentSettingsDto): Promise<PaymentSettingsDto> {
  const response = await apiClient.put<PaymentSettingsDto>("/api/settings/payments", body);
  return response.data;
}

// ---------- Queries ----------

export const paymentSettingsKey = ["settings", "payments"] as const;

export function usePaymentSettings() {
  return useQuery({ queryKey: paymentSettingsKey, queryFn: getPaymentSettings });
}

export function useUpdatePaymentSettings() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: updatePaymentSettings,
    onSuccess: (saved) => {
      queryClient.setQueryData(paymentSettingsKey, saved);
      // The member "Pay for a plan" page reads these details too.
      void queryClient.invalidateQueries({ queryKey: myPaymentRequestKeys.options() });
    },
  });
}

// ---------- Form ----------

type ErrorText = ReturnType<typeof useTranslations<"PaymentSettings.errors">>;

/** Mirrors the API: every text has a max length, and a method that is on needs its details. */
export function paymentSettingsSchema(t: ErrorText) {
  const text = (max: number) => z.string().trim().max(max, t("max", { max }));
  return z
    .object({
      instaPayEnabled: z.boolean(),
      instaPayAddress: text(INSTAPAY_ADDRESS_MAX),
      walletEnabled: z.boolean(),
      walletNumbers: text(WALLET_NUMBERS_MAX),
      bankTransferEnabled: z.boolean(),
      bankDetailsEn: text(BANK_DETAILS_MAX),
      bankDetailsAr: text(BANK_DETAILS_MAX),
      paymentNotesEn: text(PAYMENT_NOTES_MAX),
      paymentNotesAr: text(PAYMENT_NOTES_MAX),
    })
    .superRefine((v, ctx) => {
      const need = (
        on: boolean,
        value: string,
        path: string,
        key: "instaPay" | "wallet" | "bank",
      ) => {
        if (on && !value.trim()) ctx.addIssue({ code: "custom", path: [path], message: t(key) });
      };
      need(v.instaPayEnabled, v.instaPayAddress, "instaPayAddress", "instaPay");
      need(v.walletEnabled, v.walletNumbers, "walletNumbers", "wallet");
      // Bank transfer needs the details in at least one language.
      if (v.bankTransferEnabled && !v.bankDetailsEn.trim() && !v.bankDetailsAr.trim()) {
        need(true, "", "bankDetailsEn", "bank");
      }
    });
}

export type PaymentSettingsValues = z.infer<ReturnType<typeof paymentSettingsSchema>>;

export const PAYMENT_SETTINGS_FIELDS = [
  "instaPayEnabled",
  "instaPayAddress",
  "walletEnabled",
  "walletNumbers",
  "bankTransferEnabled",
  "bankDetailsEn",
  "bankDetailsAr",
  "paymentNotesEn",
  "paymentNotesAr",
] as const satisfies readonly (keyof PaymentSettingsValues)[];

export function toPaymentSettingsValues(s: PaymentSettingsDto): PaymentSettingsValues {
  return {
    instaPayEnabled: s.instaPayEnabled,
    instaPayAddress: s.instaPayAddress ?? "",
    walletEnabled: s.walletEnabled,
    walletNumbers: s.walletNumbers ?? "",
    bankTransferEnabled: s.bankTransferEnabled,
    bankDetailsEn: s.bankDetailsEn ?? "",
    bankDetailsAr: s.bankDetailsAr ?? "",
    paymentNotesEn: s.paymentNotesEn ?? "",
    paymentNotesAr: s.paymentNotesAr ?? "",
  };
}

const orNull = (value: string) => value.trim() || null;

/** One number per line: trims every line and drops the empty ones. */
const cleanLines = (value: string) =>
  value
    .split(/\r?\n/)
    .map((line) => line.trim())
    .filter(Boolean)
    .join("\n");

export function toPaymentSettingsRequest(v: PaymentSettingsValues): PaymentSettingsDto {
  return {
    instaPayEnabled: v.instaPayEnabled,
    instaPayAddress: orNull(v.instaPayAddress),
    walletEnabled: v.walletEnabled,
    walletNumbers: orNull(cleanLines(v.walletNumbers)),
    bankTransferEnabled: v.bankTransferEnabled,
    bankDetailsEn: orNull(v.bankDetailsEn),
    bankDetailsAr: orNull(v.bankDetailsAr),
    paymentNotesEn: orNull(v.paymentNotesEn),
    paymentNotesAr: orNull(v.paymentNotesAr),
  };
}
