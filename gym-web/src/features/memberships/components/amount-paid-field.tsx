"use client";

import type { UseFormRegisterReturn } from "react-hook-form";
import { useTranslations } from "next-intl";
import { Input } from "@/components/ui/input";
import { FormField, fieldProps } from "@/components/shared/form-field";
import { useFormat } from "@/hooks/use-format";

/**
 * "Paid now" in the sell and renew forms. Empty = the full price (the usual case); a smaller amount
 * leaves the rest due on the membership, and the reception collects it later.
 */
export function AmountPaidField({
  id,
  price,
  value,
  error,
  registration,
}: {
  id: string;
  /** The picked plan's price, or null before a plan is picked. */
  price: number | null;
  /** The text in the box (watched), for the "still due" hint. */
  value: string;
  error?: string;
  registration: UseFormRegisterReturn;
}) {
  const t = useTranslations("Memberships.amountPaid");
  const f = useFormat();
  const typed = value.trim() === "" ? null : Number(value);
  const due =
    price !== null && typed !== null && Number.isFinite(typed) && typed < price ? price - typed : 0;

  return (
    <FormField
      id={id}
      label={t("label")}
      error={error}
      description={due > 0 ? t("stillDue", { amount: f.money(due) }) : t("hint")}
    >
      <Input
        {...fieldProps(id, error)}
        inputMode="decimal"
        maxLength={9}
        className="w-40"
        autoComplete="off"
        placeholder={price !== null ? String(price) : t("placeholder")}
        {...registration}
      />
    </FormField>
  );
}

/** The "paid now" box more than the price: the form shows it before asking the API. */
export function amountPaidTooHigh(value: string, price: number | null): boolean {
  return price !== null && value.trim() !== "" && Number(value) > price;
}
