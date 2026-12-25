"use client";

import { useParams } from "next/navigation";
import { FileX } from "lucide-react";
import { useTranslations } from "next-intl";
import type { UseQueryResult } from "@tanstack/react-query";
import { Card } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { EmptyState } from "@/components/shared/empty-state";
import { QueryError } from "@/components/shared/query-error";
import { PrintToolbar } from "@/features/documents/components/print-toolbar";
import { Receipt } from "@/features/documents/components/receipt";
import { useAuth } from "@/features/auth/hooks";
import { useMyPaymentReceipt, usePaymentReceipt } from "@/features/documents/queries";
import { ApiError } from "@/lib/api-error";
import { isOwner } from "@/lib/roles";
import type { ReceiptResponse } from "@/types";

function ReceiptSkeleton() {
  return (
    <div className="mx-auto w-full max-w-[420px] space-y-4 rounded-xl border p-6">
      <div className="flex flex-col items-center gap-2">
        <Skeleton className="size-14 rounded-lg" />
        <Skeleton className="h-5 w-40" />
        <Skeleton className="h-3 w-56" />
      </div>
      {Array.from({ length: 8 }, (_, i) => (
        <Skeleton key={i} className="h-4 w-full" />
      ))}
    </div>
  );
}

function NotFound() {
  const t = useTranslations("Documents.receipt");
  return (
    <Card className="mx-auto max-w-[420px]">
      <EmptyState icon={FileX} title={t("notFoundTitle")} description={t("notFoundBody")} />
    </Card>
  );
}

/** A receipt page: the toolbar (not printed) and the receipt, printed alone. */
function ReceiptDocument({
  receipt,
  fallbackHref,
}: {
  receipt: UseQueryResult<ReceiptResponse>;
  fallbackHref: string;
}) {
  const t = useTranslations("Documents.receipt");
  const notFound = receipt.error instanceof ApiError && receipt.error.status === 404;

  return (
    <div className="mx-auto max-w-[420px] space-y-6 print:max-w-none print:space-y-0">
      <PrintToolbar
        backLabel={t("back")}
        fallbackHref={fallbackHref}
        printLabel={t("print")}
        canPrint={receipt.isSuccess}
      />
      {notFound ? (
        <NotFound />
      ) : receipt.isError ? (
        <QueryError
          title={t("loadError")}
          error={receipt.error}
          onRetry={() => void receipt.refetch()}
          retrying={receipt.isFetching}
        />
      ) : receipt.isPending ? (
        <ReceiptSkeleton />
      ) : (
        <Receipt receipt={receipt.data} />
      )}
    </div>
  );
}

/** The payment id from the URL, or null when it isn't a positive whole number. */
function usePaymentId(): number | null {
  const { id } = useParams<{ id: string }>();
  const paymentId = Number(id);
  return Number.isInteger(paymentId) && paymentId > 0 ? paymentId : null;
}

/** /dashboard/payments/[id]/receipt */
export function PaymentReceiptPage() {
  const paymentId = usePaymentId();
  const receipt = usePaymentReceipt(paymentId ?? 0, paymentId !== null);
  const { user } = useAuth();
  if (paymentId === null) return <NotFound />;
  // "Back" without history: the payments log is the owner's; staff go back to the members.
  const fallbackHref = user && isOwner(user.roles) ? "/dashboard/payments" : "/dashboard/members";
  return <ReceiptDocument receipt={receipt} fallbackHref={fallbackHref} />;
}

/** /me/payments/[id]/receipt: only the member's own payments (the API answers 404 otherwise). */
export function MyPaymentReceiptPage() {
  const paymentId = usePaymentId();
  const receipt = useMyPaymentReceipt(paymentId ?? 0, paymentId !== null);
  if (paymentId === null) return <NotFound />;
  return <ReceiptDocument receipt={receipt} fallbackHref="/me/payments" />;
}
