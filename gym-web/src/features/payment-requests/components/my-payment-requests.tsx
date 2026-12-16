"use client";

import { ArrowRight, Image as ImageIcon, Info, Plus, ReceiptText, Wallet, X } from "lucide-react";
import { useTranslations } from "next-intl";
import { useSearchParams } from "next/navigation";
import { toast } from "sonner";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { ConfirmDialog } from "@/components/shared/confirm-dialog";
import { EmptyState } from "@/components/shared/empty-state";
import { LocalizedText } from "@/components/shared/localized-text";
import { PageHeader } from "@/components/shared/page-header";
import { QueryError } from "@/components/shared/query-error";
import { getMyPaymentProof } from "@/features/payment-requests/api";
import { ProofImage } from "@/features/payment-requests/components/proof-image";
import { RequestStatusBadge } from "@/features/payment-requests/components/request-status-badge";
import { RequestStart } from "@/features/payment-requests/components/request-start";
import { memberErrorKey } from "@/features/payment-requests/errors";
import {
  useCancelMyPaymentRequest,
  useMyPaymentRequests,
} from "@/features/payment-requests/queries";
import type { PaymentRequestResponse } from "@/features/payment-requests/types";
import { PAYMENT_METHOD_ICON, usePaymentLabels } from "@/features/payments/payment-meta";
import { useDialogState } from "@/hooks/use-dialog-state";
import { useFormat } from "@/hooks/use-format";
import { Link } from "@/i18n/navigation";
import { isolate } from "@/lib/bidi";
import { useLocalized } from "@/lib/localized";
import { toastError } from "@/lib/notify";
import { cn } from "@/lib/utils";

const CANCELLABLE = new Set(["PendingReview", "AwaitingPayment"]);

/** /me/payment-requests: the member's transfers and online payments with their review status. */
export function MyPaymentRequests() {
  const t = useTranslations("PayForPlan.requests");
  const requests = useMyPaymentRequests();
  const searchParams = useSearchParams();
  // Set by the payment page when it sends the member back. Only a hint that something happened:
  // the real status always comes from the API list below.
  const returned = searchParams.has("status");

  return (
    <div className="space-y-6">
      <PageHeader
        title={t("title")}
        description={t("description")}
        actions={
          <Button asChild>
            <Link href="/me/pay">
              <Plus /> {t("payForPlan")}
            </Link>
          </Button>
        }
      />

      {returned && (
        <Alert>
          <Info />
          <AlertDescription>{t("returnedHint")}</AlertDescription>
        </Alert>
      )}

      {requests.isPending ? (
        <Card>
          <CardContent className="space-y-3">
            {Array.from({ length: 3 }, (_, i) => (
              <Skeleton key={i} className="h-16 w-full" />
            ))}
          </CardContent>
        </Card>
      ) : requests.isError ? (
        <QueryError
          title={t("loadError")}
          error={requests.error}
          onRetry={() => void requests.refetch()}
          retrying={requests.isFetching}
        />
      ) : requests.data.length === 0 ? (
        <Card>
          <EmptyState
            icon={Wallet}
            title={t("emptyTitle")}
            description={t("emptyBody")}
            action={
              <Button asChild>
                <Link href="/me/pay">
                  {t("payForPlan")} <ArrowRight className="rtl:rotate-180" />
                </Link>
              </Button>
            }
          />
        </Card>
      ) : (
        <RequestsList requests={requests.data} />
      )}
    </div>
  );
}

function RequestsList({ requests }: { requests: PaymentRequestResponse[] }) {
  const t = useTranslations("PayForPlan.requests");
  const tCommon = useTranslations("Common");
  const tErrors = useTranslations("PayForPlan.errors");
  const f = useFormat();
  const l = useLocalized();
  const cancel = useCancelMyPaymentRequest();
  const cancelDialog = useDialogState<PaymentRequestResponse>();
  const proofDialog = useDialogState<PaymentRequestResponse>();
  const sorted = [...requests].sort((a, b) => b.createdAt.localeCompare(a.createdAt));

  const onCancel = async () => {
    const item = cancelDialog.item;
    if (!item) return;
    try {
      await cancel.mutateAsync(item.id);
      toast.success(t("cancelled"));
    } catch (error) {
      const known = memberErrorKey(error);
      if (known) toast.error(t("cancelError"), { description: tErrors(known) });
      else toastError(t("cancelError"), error);
    } finally {
      cancelDialog.setOpen(false);
    }
  };

  const actions = (request: PaymentRequestResponse) => ({
    onCancel: CANCELLABLE.has(request.status) ? () => cancelDialog.show(request) : undefined,
    onProof: request.hasProof ? () => proofDialog.show(request) : undefined,
  });

  return (
    <Card>
      <CardHeader>
        <CardTitle className="text-lg font-semibold">{t("history")}</CardTitle>
        <CardDescription>{t("historyHint", { count: sorted.length })}</CardDescription>
      </CardHeader>
      <CardContent>
        {/* Phones get one card per request; wider screens get a table that's easy to scan. */}
        <ul className="divide-y md:hidden">
          {sorted.map((request) => (
            <RequestItem key={request.id} request={request} {...actions(request)} />
          ))}
        </ul>
        <div className="hidden md:block">
          <Table aria-label={t("title")}>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>{t("date")}</TableHead>
                <TableHead>{t("plan")}</TableHead>
                <TableHead>{t("method")}</TableHead>
                <TableHead>{t("status")}</TableHead>
                <TableHead className="text-end">{t("amount")}</TableHead>
                <TableHead className="text-end">
                  <span className="sr-only">{t("actions")}</span>
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {sorted.map((request) => {
                const { onCancel: cancelIt, onProof } = actions(request);
                return (
                  <TableRow key={request.id}>
                    <TableCell className="whitespace-nowrap text-muted-foreground">
                      {f.dateTime(request.createdAt)}
                    </TableCell>
                    <TableCell className="font-medium">
                      <LocalizedText en={request.planName} ar={request.planNameAr} />
                      <RequestStart
                        request={request}
                        audience="member"
                        className="block font-normal"
                      />
                    </TableCell>
                    <TableCell>
                      <MethodAndReference request={request} />
                    </TableCell>
                    <TableCell className="whitespace-normal">
                      <StatusWithReason request={request} />
                    </TableCell>
                    <TableCell className="text-end font-semibold tabular-nums">
                      {f.money(request.amount)}
                    </TableCell>
                    <TableCell className="text-end">
                      <RowActions request={request} onCancel={cancelIt} onProof={onProof} />
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </div>
      </CardContent>

      <ConfirmDialog
        open={cancelDialog.open}
        onOpenChange={cancelDialog.setOpen}
        title={t("cancelTitle")}
        description={
          cancelDialog.item
            ? t("cancelBody", {
                plan: isolate(l(cancelDialog.item.planName, cancelDialog.item.planNameAr)),
                amount: f.money(cancelDialog.item.amount),
              })
            : ""
        }
        confirmLabel={t("cancelConfirm")}
        cancelLabel={tCommon("close")}
        destructive
        pending={cancel.isPending}
        onConfirm={onCancel}
      />

      <Dialog open={proofDialog.open} onOpenChange={proofDialog.setOpen}>
        <DialogContent className="sm:max-w-lg">
          <DialogHeader>
            <DialogTitle>{t("proofTitle")}</DialogTitle>
            <DialogDescription>
              {proofDialog.item &&
                t("proofBody", {
                  plan: isolate(l(proofDialog.item.planName, proofDialog.item.planNameAr)),
                  date: f.date(proofDialog.item.createdAt),
                })}
            </DialogDescription>
          </DialogHeader>
          {proofDialog.open && proofDialog.item && (
            <ProofImage
              requestId={proofDialog.item.id}
              fetchProof={getMyPaymentProof}
              alt={t("proofTitle")}
            />
          )}
        </DialogContent>
      </Dialog>
    </Card>
  );
}

/** One request on a phone: plan and amount on top, the details underneath. */
function RequestItem({
  request,
  onCancel,
  onProof,
}: {
  request: PaymentRequestResponse;
  onCancel?: () => void;
  onProof?: () => void;
}) {
  const f = useFormat();
  return (
    <li className="space-y-2 py-4 first:pt-0 last:pb-0">
      <div className="flex items-start justify-between gap-3">
        <div className="min-w-0">
          <p className="truncate font-medium">
            <LocalizedText en={request.planName} ar={request.planNameAr} />
          </p>
          <p className="text-sm text-muted-foreground">{f.dateTime(request.createdAt)}</p>
          <RequestStart request={request} audience="member" className="block" />
        </div>
        <span className="text-base font-semibold whitespace-nowrap tabular-nums">
          {f.money(request.amount)}
        </span>
      </div>
      <MethodAndReference request={request} />
      <StatusWithReason request={request} />
      <RowActions
        request={request}
        onCancel={onCancel}
        onProof={onProof}
        className="justify-start"
      />
    </li>
  );
}

function MethodAndReference({ request }: { request: PaymentRequestResponse }) {
  const labels = usePaymentLabels();
  const Icon = PAYMENT_METHOD_ICON[request.method];
  return (
    <div className="space-y-0.5 text-sm">
      <span className="inline-flex items-center gap-1.5 text-muted-foreground">
        <Icon className="size-4" aria-hidden />
        {labels.method(request.method)}
      </span>
      {request.reference && (
        <p className="font-mono text-xs text-muted-foreground">
          <bdi dir="ltr">{request.reference}</bdi>
        </p>
      )}
    </div>
  );
}

/** The status badge, plus the reason when staff rejected it (the member needs to know why). */
function StatusWithReason({ request }: { request: PaymentRequestResponse }) {
  const t = useTranslations("PayForPlan.requests");
  return (
    <div className="space-y-1">
      <RequestStatusBadge status={request.status} />
      {request.status === "Rejected" && request.rejectionReason && (
        <p className="max-w-xs text-xs text-destructive" dir="auto">
          {t("rejectedReason", { reason: isolate(request.rejectionReason) })}
        </p>
      )}
      {request.status === "Approved" && request.reviewNote && (
        <p className="max-w-xs text-xs text-muted-foreground" dir="auto">
          {request.reviewNote}
        </p>
      )}
    </div>
  );
}

function RowActions({
  request,
  onCancel,
  onProof,
  className,
}: {
  request: PaymentRequestResponse;
  onCancel?: () => void;
  onProof?: () => void;
  className?: string;
}) {
  const t = useTranslations("PayForPlan.requests");
  const tDocs = useTranslations("Documents.actions");
  return (
    <div className={cn("flex flex-wrap items-center justify-end gap-1", className)}>
      {onProof && (
        <Button variant="ghost" size="sm" onClick={onProof}>
          <ImageIcon /> {t("viewProof")}
        </Button>
      )}
      {request.status === "Approved" && request.paymentId && (
        <Button variant="ghost" size="sm" asChild>
          <Link href={`/me/payments/${request.paymentId}/receipt`}>
            <ReceiptText /> {tDocs("receipt")}
          </Link>
        </Button>
      )}
      {onCancel && (
        <Button variant="ghost" size="sm" className="text-destructive" onClick={onCancel}>
          <X /> {t("cancel")}
        </Button>
      )}
    </div>
  );
}
