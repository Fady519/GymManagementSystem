"use client";

import { useState } from "react";
import {
  CheckCircle2,
  ExternalLink,
  IdCard,
  Loader2,
  ReceiptText,
  StickyNote,
  XCircle,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import {
  Sheet,
  SheetContent,
  SheetDescription,
  SheetHeader,
  SheetTitle,
} from "@/components/ui/sheet";
import { Textarea } from "@/components/ui/textarea";
import { LocalizedText } from "@/components/shared/localized-text";
import { getPaymentProof } from "@/features/payment-requests/api";
import { ProofImage } from "@/features/payment-requests/components/proof-image";
import { RequestStatusBadge } from "@/features/payment-requests/components/request-status-badge";
import { RequestStart } from "@/features/payment-requests/components/request-start";
import { reviewErrorKey } from "@/features/payment-requests/errors";
import {
  useApprovePaymentRequest,
  useRejectPaymentRequest,
} from "@/features/payment-requests/queries";
import { NOTE_MAX, REJECT_REASON_MAX } from "@/features/payment-requests/schemas";
import type { PaymentRequestResponse } from "@/features/payment-requests/types";
import { usePaymentLabels } from "@/features/payments/payment-meta";
import { useFormat } from "@/hooks/use-format";
import { useGymTime } from "@/hooks/use-gym-time";
import { directionOf } from "@/i18n/routing";
import { Link } from "@/i18n/navigation";
import { isolate } from "@/lib/bidi";
import { useLocalized } from "@/lib/localized";
import { toastError } from "@/lib/notify";

type ReviewSheetProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  request: PaymentRequestResponse | null;
};

/**
 * Everything staff need to check a transfer: who, what, the reference, the member's note and the
 * screenshot, then Approve (creates the membership and the payment) or Reject (with a reason the
 * member sees). Decided requests open read-only, with who decided and links to the results.
 */
export function ReviewRequestSheet({ open, onOpenChange, request }: ReviewSheetProps) {
  const t = useTranslations("PaymentRequests.review");
  const side = directionOf(useLocale()) === "rtl" ? "left" : "right";

  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetContent side={side} className="w-full gap-0 sm:max-w-lg">
        <SheetHeader className="border-b">
          <SheetTitle className="text-lg">{t("title")}</SheetTitle>
          <SheetDescription>
            {request ? t("subtitle", { name: isolate(request.memberName) }) : ""}
          </SheetDescription>
        </SheetHeader>
        {request && (
          // Keyed by id so the note/reason boxes start empty for each request.
          <ReviewBody key={request.id} request={request} onDone={() => onOpenChange(false)} />
        )}
      </SheetContent>
    </Sheet>
  );
}

function ReviewBody({ request, onDone }: { request: PaymentRequestResponse; onDone: () => void }) {
  const t = useTranslations("PaymentRequests.review");
  const f = useFormat();
  const l = useLocalized();
  const labels = usePaymentLabels();

  return (
    <div className="flex-1 space-y-6 overflow-y-auto p-4">
      <div className="flex items-center justify-between gap-3 rounded-lg bg-muted/50 p-4">
        <div className="min-w-0">
          <p className="truncate font-semibold">
            <LocalizedText en={request.planName} ar={request.planNameAr} />
          </p>
          <p className="text-sm text-muted-foreground">{f.dateTime(request.createdAt)}</p>
        </div>
        <div className="text-end">
          <p className="text-2xl font-extrabold tabular-nums">{f.money(request.amount)}</p>
          <RequestStatusBadge status={request.status} />
        </div>
      </div>

      <dl className="grid grid-cols-2 gap-x-4 gap-y-3 text-sm">
        <Item label={t("member")}>
          <Link href={`/dashboard/members/${request.memberId}`} className="hover:underline">
            <bdi>{request.memberName}</bdi>
          </Link>
        </Item>
        <Item label={t("phone")}>
          <bdi dir="ltr">{request.memberPhone}</bdi>
        </Item>
        <Item label={t("method")}>{labels.method(request.method)}</Item>
        <Item label={t("startsOn")}>
          <RequestStart
            request={request}
            audience="staff"
            className="text-sm font-medium whitespace-normal"
          />
        </Item>
        <Item label={t("reference")}>
          {request.reference ? (
            <bdi dir="ltr" className="font-mono">
              {request.reference}
            </bdi>
          ) : (
            "–"
          )}
        </Item>
        {request.gatewayProvider && (
          <Item label={t("gateway")}>
            <bdi dir="ltr">{request.gatewayProvider}</bdi>
          </Item>
        )}
      </dl>

      {request.memberNote && (
        <div className="space-y-1">
          <p className="text-sm text-muted-foreground">{t("memberNote")}</p>
          <p className="flex items-start gap-2 rounded-md bg-muted/60 p-3 text-sm" dir="auto">
            <StickyNote className="mt-0.5 size-4 shrink-0 text-muted-foreground" aria-hidden />
            <span className="whitespace-pre-line">{request.memberNote}</span>
          </p>
        </div>
      )}

      <div className="space-y-2">
        <p className="text-sm text-muted-foreground">{t("proof")}</p>
        {request.hasProof ? (
          <ProofImage
            requestId={request.id}
            fetchProof={getPaymentProof}
            alt={t("proofAlt", {
              name: request.memberName,
              plan: l(request.planName, request.planNameAr),
            })}
          />
        ) : (
          <p className="rounded-lg border border-dashed p-4 text-center text-sm text-muted-foreground">
            {t("noProof")}
          </p>
        )}
      </div>

      {request.status === "PendingReview" ? (
        <ReviewActions request={request} onDone={onDone} />
      ) : (
        <Decision request={request} />
      )}
    </div>
  );
}

function Item({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="min-w-0 space-y-0.5">
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="truncate font-medium">{children}</dd>
    </div>
  );
}

/** What was decided, by whom and when, and links to the membership and receipt it created. */
function Decision({ request }: { request: PaymentRequestResponse }) {
  const t = useTranslations("PaymentRequests.review");
  const f = useFormat();
  const reviewed = request.reviewedAt
    ? t("reviewedBy", {
        name: isolate(request.reviewedBy ?? t("system")),
        date: f.dateTime(request.reviewedAt),
      })
    : null;

  return (
    <div className="space-y-3 border-t pt-4 text-sm">
      {reviewed && <p className="text-muted-foreground">{reviewed}</p>}
      {request.status === "Rejected" && request.rejectionReason && (
        <div className="space-y-1">
          <p className="text-muted-foreground">{t("rejectionReason")}</p>
          <p className="rounded-md bg-destructive/10 p-3 text-destructive" dir="auto">
            {request.rejectionReason}
          </p>
        </div>
      )}
      {request.reviewNote && (
        <div className="space-y-1">
          <p className="text-muted-foreground">{t("reviewNote")}</p>
          <p className="rounded-md bg-muted/60 p-3" dir="auto">
            {request.reviewNote}
          </p>
        </div>
      )}
      {request.status === "Approved" && (
        <div className="flex flex-wrap gap-2">
          {request.membershipId && (
            <Button variant="outline" size="sm" asChild>
              <Link href={`/dashboard/members/${request.memberId}?tab=memberships`}>
                <IdCard /> {t("openMembership")}
              </Link>
            </Button>
          )}
          {request.paymentId && (
            <Button variant="outline" size="sm" asChild>
              <Link href={`/dashboard/payments/${request.paymentId}/receipt`}>
                <ReceiptText /> {t("openReceipt")} <ExternalLink className="opacity-60" />
              </Link>
            </Button>
          )}
        </div>
      )}
    </div>
  );
}

function ReviewActions({
  request,
  onDone,
}: {
  request: PaymentRequestResponse;
  onDone: () => void;
}) {
  const t = useTranslations("PaymentRequests.review");
  const f = useFormat();
  const l = useLocalized();
  const gt = useGymTime();
  const approve = useApprovePaymentRequest();
  const reject = useRejectPaymentRequest();
  const [mode, setMode] = useState<"approve" | "reject">("approve");
  const [note, setNote] = useState("");
  const [reason, setReason] = useState("");
  const [reasonError, setReasonError] = useState<string | null>(null);
  const busy = approve.isPending || reject.isPending;

  /**
   * 409s mean someone else already decided: say so, and close (the inbox is refreshed).
   * HasActiveMembership is different: the request is still pending and the message says to
   * reject it, so stay open on the Reject form.
   */
  const onError = (title: string, error: unknown) => {
    const known = reviewErrorKey(error);
    if (known === "hasActiveMembership") {
      toast.error(t(`errors.${known}`));
      setMode("reject");
    } else if (known) {
      toast.error(t(`errors.${known}`));
      onDone();
    } else {
      toastError(title, error);
    }
  };

  const onApprove = async () => {
    try {
      const saved = await approve.mutateAsync({ id: request.id, note: note.trim() || null });
      const texts = {
        name: isolate(saved.memberName),
        plan: isolate(l(saved.planName, saved.planNameAr)),
        amount: f.money(saved.amount),
      };
      toast.success(t("approved"), {
        description:
          saved.startsOn && saved.startsOn > gt.today()
            ? t("approvedBodyUpcoming", { ...texts, date: f.plainDate(saved.startsOn) })
            : t("approvedBody", texts),
      });
      onDone();
    } catch (error) {
      onError(t("approveError"), error);
    }
  };

  const onReject = async () => {
    const trimmed = reason.trim();
    if (!trimmed) {
      setReasonError(t("reasonRequired"));
      return;
    }
    try {
      await reject.mutateAsync({ id: request.id, reason: trimmed });
      toast.success(t("rejected"), {
        description: t("rejectedBody", { name: isolate(request.memberName) }),
      });
      onDone();
    } catch (error) {
      onError(t("rejectError"), error);
    }
  };

  return (
    <div className="space-y-4 border-t pt-4">
      <div className="grid grid-cols-2 gap-2" role="radiogroup" aria-label={t("decision")}>
        <Button
          type="button"
          role="radio"
          aria-checked={mode === "approve"}
          variant={mode === "approve" ? "default" : "outline"}
          onClick={() => setMode("approve")}
          disabled={busy}
        >
          <CheckCircle2 /> {t("approve")}
        </Button>
        <Button
          type="button"
          role="radio"
          aria-checked={mode === "reject"}
          variant={mode === "reject" ? "destructive" : "outline"}
          onClick={() => setMode("reject")}
          disabled={busy}
        >
          <XCircle /> {t("reject")}
        </Button>
      </div>

      {mode === "approve" ? (
        <div className="space-y-3">
          <p className="text-sm text-muted-foreground">{t("approveHint")}</p>
          <div className="grid gap-2">
            <Label htmlFor="review-note">{t("noteLabel")}</Label>
            <Textarea
              id="review-note"
              value={note}
              onChange={(event) => setNote(event.target.value)}
              maxLength={NOTE_MAX}
              rows={2}
              dir="auto"
            />
          </div>
          <Button className="w-full" onClick={onApprove} disabled={busy}>
            {approve.isPending ? <Loader2 className="animate-spin" /> : <CheckCircle2 />}
            {t("approveConfirm", { amount: f.money(request.amount) })}
          </Button>
        </div>
      ) : (
        <div className="space-y-3">
          <div className="grid gap-2">
            <Label htmlFor="review-reason">{t("reasonLabel")}</Label>
            <Textarea
              id="review-reason"
              value={reason}
              onChange={(event) => {
                setReason(event.target.value);
                if (reasonError) setReasonError(null);
              }}
              maxLength={REJECT_REASON_MAX}
              rows={3}
              dir="auto"
              placeholder={t("reasonPlaceholder")}
              aria-invalid={reasonError ? true : undefined}
              aria-describedby={reasonError ? "review-reason-error" : "review-reason-hint"}
            />
            {reasonError ? (
              <p id="review-reason-error" role="alert" className="text-sm text-destructive">
                {reasonError}
              </p>
            ) : (
              <p id="review-reason-hint" className="text-sm text-muted-foreground">
                {t("reasonHint")}
              </p>
            )}
          </div>
          <Button variant="destructive" className="w-full" onClick={onReject} disabled={busy}>
            {reject.isPending ? <Loader2 className="animate-spin" /> : <XCircle />}
            {t("rejectConfirm")}
          </Button>
        </div>
      )}
    </div>
  );
}
