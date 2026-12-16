"use client";

import { useTranslations } from "next-intl";
import { useFormat } from "@/hooks/use-format";
import { usePaymentRequestCounts } from "@/features/payment-requests/queries";
import { cn } from "@/lib/utils";

/**
 * The number of transfers waiting for review, next to "Payment requests" in the admin sidebar.
 * Updated live by the staff notifications hub, with a slower poll as a safety net (see
 * usePaymentRequestCounts). Nothing is shown at zero.
 */
export function PaymentRequestsNavBadge({ active }: { active: boolean }) {
  const t = useTranslations("PaymentRequests");
  const f = useFormat();
  const counts = usePaymentRequestCounts();
  const pending = counts.data?.pendingReview ?? 0;
  if (pending === 0) return null;

  return (
    <span
      className={cn(
        "ms-auto inline-flex h-5 min-w-5 items-center justify-center rounded-full px-1.5 text-xs font-semibold tabular-nums",
        active ? "bg-primary-foreground text-primary" : "bg-primary text-primary-foreground",
      )}
      aria-label={t("navBadge", { count: pending })}
    >
      {f.number(pending)}
    </span>
  );
}
