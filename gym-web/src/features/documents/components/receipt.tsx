"use client";

import Image from "next/image";
import { useLocale, useTranslations } from "next-intl";
import { DEFAULT_LOGO } from "@/features/documents/components/membership-card";
import { localized } from "@/lib/localized";
import { useFormat } from "@/hooks/use-format";
import { isolateLtr } from "@/lib/bidi";
import { cn } from "@/lib/utils";
import type { ReceiptResponse } from "@/types";

/** One "label ........ value" line of the receipt. */
function Line({
  label,
  children,
  className,
}: {
  label: string;
  children: React.ReactNode;
  className?: string;
}) {
  return (
    <div className={cn("flex items-baseline justify-between gap-4 py-1", className)}>
      <dt className="shrink-0 text-muted-foreground">{label}</dt>
      <dd className="min-w-0 text-end font-medium break-words">{children}</dd>
    </div>
  );
}

/** A dashed line, like the tear-off lines on a till receipt. */
function Divider() {
  return <hr className="my-3 border-t border-dashed" />;
}

/**
 * A printable payment receipt. Narrow and centred on screen (like a till slip), clean black on
 * white on paper, so it works on A4 and on 80 mm receipt printers.
 */
export function Receipt({ receipt }: { receipt: ReceiptResponse }) {
  const t = useTranslations("Documents.receipt");
  const tEnums = useTranslations("Enums");
  const locale = useLocale();
  const f = useFormat();
  const refund = receipt.type === "Refund";
  const plan = localized(locale, receipt.planName, receipt.planNameAr) ?? receipt.planName;
  const { gym } = receipt;

  return (
    <article
      aria-label={t("label", { number: isolateLtr(receipt.receiptNumber) })}
      className="mx-auto w-full max-w-[420px] rounded-xl border bg-card p-6 text-sm text-card-foreground shadow-sm print:max-w-[110mm] print:rounded-none print:border-0 print:p-0 print:shadow-none"
    >
      {/* Gym header */}
      <header className="flex flex-col items-center gap-1 text-center">
        <Image
          src={gym.logoUrl || DEFAULT_LOGO}
          alt=""
          width={96}
          height={96}
          unoptimized
          className="mb-1 size-14 rounded-lg bg-white object-contain p-0.5 print-exact"
        />
        <p className="text-lg font-extrabold tracking-tight uppercase">
          <bdi>{gym.gymName}</bdi>
        </p>
        {gym.address && (
          <p dir="auto" className="text-xs text-muted-foreground">
            {gym.address}
          </p>
        )}
        <p className="flex flex-wrap justify-center gap-x-3 text-xs text-muted-foreground">
          {gym.phone && <span dir="ltr">{gym.phone}</span>}
          {gym.email && <span dir="ltr">{gym.email}</span>}
        </p>
      </header>

      <Divider />

      {/* Title, number and date */}
      <div className="space-y-1 text-center">
        <h1 className={cn("text-base font-bold uppercase", refund && "text-destructive")}>
          {refund ? t("refundTitle") : t("title")}
        </h1>
        <p className="font-mono text-sm font-semibold tracking-wider">
          <span dir="ltr">{receipt.receiptNumber}</span>
        </p>
        <p className="text-xs text-muted-foreground">{f.dateTime(receipt.paidAt)}</p>
      </div>

      <Divider />

      <dl>
        <Line label={t("member")}>
          <bdi>{receipt.memberName}</bdi>
        </Line>
        <Line label={t("memberNumber")}>
          <span dir="ltr" className="font-mono">
            {receipt.memberNumber}
          </span>
        </Line>
        {receipt.memberPhone && (
          <Line label={t("phone")}>
            <span dir="ltr" className="tabular-nums">
              {receipt.memberPhone}
            </span>
          </Line>
        )}
      </dl>

      <Divider />

      <dl>
        <Line label={t("plan")}>
          <bdi>{plan}</bdi>
        </Line>
        <Line label={t("period")}>
          {t("periodValue", {
            start: f.date(receipt.membershipStartDate),
            end: f.date(receipt.membershipEndDate),
          })}
        </Line>
        <Line label={t("type")}>{tEnums(`PaymentType.${receipt.type}`)}</Line>
        <Line label={t("method")}>{tEnums(`PaymentMethod.${receipt.method}`)}</Line>
        {receipt.reference && (
          <Line label={t("reference")}>
            <span dir="ltr" className="font-mono break-all">
              {receipt.reference}
            </span>
          </Line>
        )}
      </dl>

      <Divider />

      {/* The amount: refunds are money going back to the member, shown negative. */}
      <dl>
        <Line label={refund ? t("refunded") : t("total")} className="py-2 text-base">
          <span
            className={cn(
              "text-xl font-extrabold whitespace-nowrap tabular-nums",
              refund && "text-destructive",
            )}
          >
            {f.money(refund ? -receipt.amount : receipt.amount)}
          </span>
        </Line>
        {!refund && receipt.refundedAmount > 0 && (
          <>
            <Line label={t("refundedLater")} className="text-destructive">
              <span className="whitespace-nowrap tabular-nums">
                {f.money(-receipt.refundedAmount)}
              </span>
            </Line>
            <Line label={t("netPaid")}>
              <span className="font-semibold whitespace-nowrap tabular-nums">
                {f.money(receipt.amount - receipt.refundedAmount)}
              </span>
            </Line>
          </>
        )}
        {!refund && receipt.amountDueAfter > 0 && (
          <>
            <Line label={t("price")}>
              <span className="whitespace-nowrap tabular-nums">{f.money(receipt.pricePaid)}</span>
            </Line>
            <Line label={t("stillDue")}>
              <span className="font-semibold whitespace-nowrap tabular-nums">
                {f.money(receipt.amountDueAfter)}
              </span>
            </Line>
          </>
        )}
      </dl>

      {(receipt.notes || receipt.receivedBy) && <Divider />}

      <dl>
        {receipt.notes && (
          <div className="py-1">
            <dt className="text-muted-foreground">{t("notes")}</dt>
            <dd dir="auto" className="mt-0.5 whitespace-pre-line">
              {receipt.notes}
            </dd>
          </div>
        )}
        {receipt.receivedBy && (
          <Line label={t("receivedBy")}>
            <bdi>{receipt.receivedBy}</bdi>
          </Line>
        )}
      </dl>

      <Divider />

      <p className="text-center text-xs text-muted-foreground">{t("thanks")}</p>
    </article>
  );
}
