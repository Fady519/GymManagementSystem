"use client";

import { useTranslations } from "next-intl";
import { useFormat } from "@/hooks/use-format";
import { cn } from "@/lib/utils";

/** "EGP 200 still due", under a membership's price (nothing when it is paid in full). */
export function AmountDueNote({ amount, className }: { amount: number; className?: string }) {
  const t = useTranslations("Memberships.amountPaid");
  const f = useFormat();
  if (amount <= 0) return null;
  return (
    <span
      className={cn(
        "block text-xs font-medium text-amber-700 tabular-nums dark:text-amber-400",
        className,
      )}
    >
      {t("stillDue", { amount: f.money(amount) })}
    </span>
  );
}
