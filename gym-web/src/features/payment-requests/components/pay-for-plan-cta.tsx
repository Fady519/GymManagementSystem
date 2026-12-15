"use client";

import { ArrowRight, Wallet } from "lucide-react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Link } from "@/i18n/navigation";
import type { MembershipResponse } from "@/types";

/**
 * A small "Pay for a plan" prompt on the member home page, only when the member can actually buy:
 * no running membership (none yet or expired). One membership at a time, so nothing while one runs.
 */
export function PayForPlanCta({ memberships }: { memberships: MembershipResponse[] }) {
  const t = useTranslations("PayForPlan.cta");
  const running = memberships.some(
    (m) => m.state === "Active" || m.state === "Frozen" || m.state === "Upcoming",
  );
  if (running) return null;
  const reason = memberships.some((m) => m.state === "Expired") ? "expired" : "none";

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
