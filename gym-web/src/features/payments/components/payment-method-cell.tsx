"use client";

import { useTranslations } from "next-intl";
import type { PaymentMethod } from "@/types";

/** The payment method, with the reference / transaction number (when there is one) under it. */
export function PaymentMethodCell({
  method,
  reference,
}: {
  method: PaymentMethod;
  reference?: string | null;
}) {
  const tEnums = useTranslations("Enums");
  return (
    <div className="min-w-0">
      <span className="whitespace-nowrap">{tEnums(`PaymentMethod.${method}`)}</span>
      {reference && <PaymentReference reference={reference} />}
    </div>
  );
}

/** "Ref. 123456" as a small secondary line (numbers stay left-to-right in Arabic). */
export function PaymentReference({
  reference,
  className,
}: {
  reference: string;
  className?: string;
}) {
  const t = useTranslations("Payments");
  return (
    <span
      className={
        className ?? "block max-w-44 truncate text-xs text-muted-foreground"
      }
      title={reference}
    >
      {t("referenceShort")}{" "}
      <bdi className="font-mono">{reference}</bdi>
    </span>
  );
}
