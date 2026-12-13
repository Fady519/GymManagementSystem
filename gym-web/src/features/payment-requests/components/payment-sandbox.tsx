"use client";

import { useState } from "react";
import { CheckCircle2, FlaskConical, Loader2, RotateCcw, XCircle } from "lucide-react";
import { useTranslations } from "next-intl";
import { useSearchParams } from "next/navigation";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { LocalizedText } from "@/components/shared/localized-text";
import { PageHeader } from "@/components/shared/page-header";
import { memberErrorKey } from "@/features/payment-requests/errors";
import { useCompleteFakePayment, useMyPaymentRequests } from "@/features/payment-requests/queries";
import type { PaymentRequestResponse } from "@/features/payment-requests/types";
import { useFormat } from "@/hooks/use-format";
import { Link } from "@/i18n/navigation";
import { apiErrorMessage } from "@/lib/api-error";

/**
 * /me/pay/sandbox?ref=<reference>: the local/demo payment provider's checkout page. No card is
 * charged: the member picks "pay" or "fail" and the API finishes the request as a real gateway would.
 */
export function PaymentSandbox() {
  const t = useTranslations("PayForPlan.sandbox");
  const tErrors = useTranslations("PayForPlan.errors");
  const f = useFormat();
  const reference = useSearchParams().get("ref")?.trim() ?? "";
  const requests = useMyPaymentRequests();
  const complete = useCompleteFakePayment();
  const [result, setResult] = useState<PaymentRequestResponse | null>(null);
  const [error, setError] = useState<string | null>(null);

  // The list doesn't show the gateway reference, so the newest unpaid online request is the one.
  const pending = requests.data
    ?.filter((r) => r.status === "AwaitingPayment")
    .sort((a, b) => b.createdAt.localeCompare(a.createdAt))[0];

  const finish = async (success: boolean) => {
    setError(null);
    try {
      setResult(await complete.mutateAsync({ reference, success }));
    } catch (err) {
      const known = memberErrorKey(err);
      setError(known ? tErrors(known) : apiErrorMessage(err));
    }
  };

  return (
    <div className="mx-auto max-w-lg space-y-6">
      <PageHeader title={t("title")} description={t("description")} />

      <Alert className="border-warning/40 bg-warning/10 text-warning">
        <FlaskConical />
        <AlertTitle>{t("bannerTitle")}</AlertTitle>
        <AlertDescription className="text-warning/90">{t("bannerBody")}</AlertDescription>
      </Alert>

      {result ? (
        <SandboxResult result={result} />
      ) : (
        <Card>
          <CardHeader>
            <CardTitle className="text-lg">{t("summary")}</CardTitle>
            <CardDescription>
              {t("reference")}{" "}
              <bdi dir="ltr" className="font-mono">
                {reference || "–"}
              </bdi>
            </CardDescription>
          </CardHeader>
          <CardContent className="space-y-5">
            {requests.isPending ? (
              <Skeleton className="h-16 w-full" />
            ) : pending ? (
              <div className="flex items-center justify-between gap-3 rounded-lg bg-muted/50 p-4">
                <span className="font-medium">
                  <LocalizedText en={pending.planName} ar={pending.planNameAr} />
                </span>
                <span className="text-2xl font-extrabold tabular-nums">
                  {f.money(pending.amount)}
                </span>
              </div>
            ) : (
              <p className="text-sm text-muted-foreground">{t("noPending")}</p>
            )}

            {!reference && <p className="text-sm text-destructive">{t("noReference")}</p>}
            {error && (
              <p role="alert" className="text-sm text-destructive">
                {error}
              </p>
            )}

            <div className="flex flex-col gap-2 sm:flex-row">
              <Button
                className="flex-1"
                onClick={() => finish(true)}
                disabled={!reference || complete.isPending}
              >
                {complete.isPending && complete.variables?.success ? (
                  <Loader2 className="animate-spin" />
                ) : (
                  <CheckCircle2 />
                )}
                {t("pay")}
              </Button>
              <Button
                variant="outline"
                className="flex-1 text-destructive"
                onClick={() => finish(false)}
                disabled={!reference || complete.isPending}
              >
                {complete.isPending && complete.variables?.success === false ? (
                  <Loader2 className="animate-spin" />
                ) : (
                  <XCircle />
                )}
                {t("fail")}
              </Button>
            </div>
          </CardContent>
        </Card>
      )}
    </div>
  );
}

function SandboxResult({ result }: { result: PaymentRequestResponse }) {
  const t = useTranslations("PayForPlan.sandbox");
  const f = useFormat();
  const approved = result.status === "Approved";

  return (
    <Card className={approved ? "border-success/40" : "border-destructive/40"}>
      <CardContent className="flex flex-col items-center gap-3 text-center">
        <span
          className={
            approved
              ? "flex size-14 items-center justify-center rounded-full bg-success/10 text-success"
              : "flex size-14 items-center justify-center rounded-full bg-destructive/10 text-destructive"
          }
        >
          {approved ? <CheckCircle2 className="size-7" /> : <XCircle className="size-7" />}
        </span>
        <p className="text-lg font-semibold">{approved ? t("successTitle") : t("failedTitle")}</p>
        <p className="max-w-sm text-sm text-muted-foreground">
          {approved ? t("successBody", { amount: f.money(result.amount) }) : t("failedBody")}
        </p>
        <div className="mt-2 flex flex-wrap justify-center gap-2">
          {approved ? (
            <>
              <Button asChild>
                <Link href="/me">{t("toMembership")}</Link>
              </Button>
              {result.paymentId && (
                <Button variant="outline" asChild>
                  <Link href={`/me/payments/${result.paymentId}/receipt`}>{t("receipt")}</Link>
                </Button>
              )}
            </>
          ) : (
            <Button asChild>
              <Link href="/me/pay">
                <RotateCcw /> {t("tryAgain")}
              </Link>
            </Button>
          )}
        </div>
      </CardContent>
    </Card>
  );
}
