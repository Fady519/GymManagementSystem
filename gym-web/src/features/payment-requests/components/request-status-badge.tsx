"use client";

import { useTranslations } from "next-intl";
import { Badge } from "@/components/ui/badge";
import { cn } from "@/lib/utils";
import type { PaymentRequestStatus } from "@/features/payment-requests/types";

/** Badge colours per request status, theme tokens only (they follow the brand colour and dark mode). */
const STATUS_CLASSES: Record<PaymentRequestStatus, string> = {
  AwaitingPayment: "border-info/30 bg-info/10 text-info",
  PendingReview: "border-warning/30 bg-warning/10 text-warning",
  Approved: "border-success/30 bg-success/15 text-success",
  Rejected: "border-destructive/30 bg-destructive/10 text-destructive",
  Cancelled: "border-border bg-muted text-muted-foreground",
  Failed: "border-border bg-muted text-muted-foreground",
};

/** The coloured status of a payment request, the same for members and staff. */
export function RequestStatusBadge({
  status,
  className,
}: {
  status: PaymentRequestStatus;
  className?: string;
}) {
  const t = useTranslations("PaymentRequests.status");
  return (
    <Badge variant="outline" className={cn(STATUS_CLASSES[status], className)}>
      {t(status)}
    </Badge>
  );
}
