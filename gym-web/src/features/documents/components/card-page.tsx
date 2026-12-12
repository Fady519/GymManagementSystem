"use client";

import { useParams } from "next/navigation";
import { CreditCard } from "lucide-react";
import { useTranslations } from "next-intl";
import type { UseQueryResult } from "@tanstack/react-query";
import { Card } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { EmptyState } from "@/components/shared/empty-state";
import { QueryError } from "@/components/shared/query-error";
import { MembershipCard } from "@/features/documents/components/membership-card";
import { PrintToolbar } from "@/features/documents/components/print-toolbar";
import { useMemberCard, useMyCard } from "@/features/documents/queries";
import { ApiError } from "@/lib/api-error";
import type { MembershipCardResponse } from "@/types";

/**
 * A membership card page: the card enlarged on screen, and printed alone at its exact size
 * (the app shell and the toolbar are hidden when printing).
 */
function CardDocument({
  card,
  fallbackHref,
  backLabel,
}: {
  card: UseQueryResult<MembershipCardResponse>;
  fallbackHref: string;
  backLabel: string;
}) {
  const t = useTranslations("Documents.card");
  const notFound = card.error instanceof ApiError && card.error.status === 404;

  return (
    <div className="mx-auto max-w-3xl space-y-6 print:max-w-none print:space-y-0">
      <PrintToolbar
        backLabel={backLabel}
        fallbackHref={fallbackHref}
        printLabel={t("print")}
        canPrint={card.isSuccess}
      />

      {notFound ? (
        <Card>
          <EmptyState
            icon={CreditCard}
            title={t("notFoundTitle")}
            description={t("notFoundBody")}
          />
        </Card>
      ) : card.isError ? (
        <QueryError
          title={t("loadError")}
          error={card.error}
          onRetry={() => void card.refetch()}
          retrying={card.isFetching}
        />
      ) : card.isPending ? (
        <div className="flex justify-center py-6">
          <Skeleton className="aspect-[85.6/54] w-full max-w-[34rem] rounded-2xl" />
        </div>
      ) : (
        <>
          {/* Bigger on screen; zoom goes back to 1 on paper so the card is exactly 85.6 × 54 mm. */}
          <div className="flex justify-center overflow-x-auto py-6 print:block print:overflow-visible print:py-0">
            <div className="[zoom:1.1] sm:[zoom:1.6] print:[zoom:1]!">
              <MembershipCard card={card.data} />
            </div>
          </div>
          <p className="text-center text-sm text-muted-foreground print:hidden">{t("printHint")}</p>
        </>
      )}
    </div>
  );
}

/** /dashboard/members/[id]/card: a member's card, printed at the front desk. */
export function MemberCardPage() {
  const t = useTranslations("Documents.card");
  const { id } = useParams<{ id: string }>();
  const memberId = Number(id);
  const valid = Number.isInteger(memberId) && memberId > 0;
  const card = useMemberCard(memberId, valid);
  const href = valid ? `/dashboard/members/${memberId}` : "/dashboard/members";

  if (!valid) {
    return (
      <Card>
        <EmptyState icon={CreditCard} title={t("notFoundTitle")} description={t("notFoundBody")} />
      </Card>
    );
  }

  return <CardDocument card={card} fallbackHref={href} backLabel={t("backToMember")} />;
}

/** /me/qr/card: the member's own card, to print at home or save as a PDF. */
export function MyCardPage() {
  const t = useTranslations("Documents.card");
  const card = useMyCard();
  return <CardDocument card={card} fallbackHref="/me/qr" backLabel={t("backToQr")} />;
}
