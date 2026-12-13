"use client";

import { ArrowRight, Wallet } from "lucide-react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { useNow } from "@/hooks/use-now";
import { Link } from "@/i18n/navigation";
import { daysUntil } from "@/lib/format";
import type { MembershipResponse } from "@/types";

/** Days left at or below this number count as "ending soon" (same as the membership card). */
const ENDING_SOON_DAYS = 7;

/**
 * A small "Pay for a plan" prompt on the member home page, only when it helps: no running
 * membership (none yet or expired), or the current one ends soon and nothing is queued after it.
 */
export function PayForPlanCta({ memberships }: { memberships: MembershipResponse[] }) {
  const t = useTranslations("PayForPlan.cta");
  const now = useNow();
  const current = memberships.find((m) => m.state === "Active" || m.state === "Frozen");
  const upcoming = memberships.find((m) => m.state === "Upcoming");

  let reason: "none" | "expired" | "endingSoon" | null = null;
  if (!current && !upcoming) {
    reason = memberships.some((m) => m.state === "Expired") ? "expired" : "none";
  } else if (current && !upcoming && now && daysUntil(current.endDate, now) <= ENDING_SOON_DAYS) {
    reason = "endingSoon";
  }
  if (!reason) return null;

  return (
    <div className="flex flex-col gap-3 rounded-xl border border-primary/30 bg-primary/5 p-4 sm:flex-row sm:items-center sm:justify-between">
      <div className="flex items-start gap-3">
        <span className="flex size-9 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary">
          <Wallet className="size-4" />
        </span>
        <div>
          <p className="font-semibold">{t(`${reason}Title`)}</p>
          <p className="text-sm text-muted-foreground">{t("body")}</p>
        </div>
      </div>
      <Button asChild size="sm" className="shrink-0">
        <Link href="/me/pay">
          {t("button")} <ArrowRight className="rtl:rotate-180" />
        </Link>
      </Button>
    </div>
  );
}
