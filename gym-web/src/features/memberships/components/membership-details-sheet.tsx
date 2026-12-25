"use client";

import { CalendarRange, Receipt, Snowflake, UserRound } from "lucide-react";
import { useTranslations } from "next-intl";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  Sheet,
  SheetContent,
  SheetDescription,
  SheetHeader,
  SheetTitle,
} from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { QueryError } from "@/components/shared/query-error";
import { MembershipStateBadge } from "@/components/shared/membership-state-badge";
import { isolate } from "@/lib/bidi";
import { useMembership } from "@/features/memberships/queries";
import { PAYMENT_TYPE_STYLE } from "@/features/payments/payment-meta";
import { PaymentReference } from "@/features/payments/components/payment-method-cell";
import { useFormat } from "@/hooks/use-format";
import { cn } from "@/lib/utils";
import { useLocalized } from "@/lib/localized";
import type { MembershipResponse } from "@/types";
import { Link } from "@/i18n/navigation";

/** Days a freeze really used when it ended early: a started day counts (same rule as the API). */
function usedDays(start: string, endedAt: string): number {
  const ms = new Date(endedAt).getTime() - new Date(start).getTime();
  return Math.max(1, Math.ceil(ms / (24 * 60 * 60 * 1000)));
}

type MembershipDetailsSheetProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  membership: MembershipResponse | null;
  /** The action buttons (renew, freeze...) come from the page, which owns the dialogs. */
  actions?: React.ReactNode;
};

function Section({
  icon: Icon,
  title,
  children,
}: {
  icon: typeof Receipt;
  title: string;
  children: React.ReactNode;
}) {
  return (
    <section className="space-y-3">
      <h3 className="flex items-center gap-2 text-sm font-semibold">
        <Icon className="size-4 text-muted-foreground" /> {title}
      </h3>
      {children}
    </section>
  );
}

/** One membership's full story: the period, every payment and every freeze. */
export function MembershipDetailsSheet({
  open,
  onOpenChange,
  membership,
  actions,
}: MembershipDetailsSheetProps) {
  const l = useLocalized();
  const t = useTranslations("Memberships.details");
  const tCols = useTranslations("Members.columns");
  const tEnums = useTranslations("Enums");
  const f = useFormat();
  const details = useMembership(open && membership ? membership.id : null);
  // Show the row we already have while the details load, then the fresh data.
  const current = details.data?.membership ?? membership;

  const cancelledText = (m: MembershipResponse) => {
    const date = m.cancelledAt ? f.date(m.cancelledAt) : null;
    if (m.cancellationReason) {
      const reason = isolate(m.cancellationReason);
      return date ? t("cancelledOnReason", { date, reason }) : t("cancelledReason", { reason });
    }
    return date ? t("cancelledOn", { date }) : t("cancelled");
  };

  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetContent className="w-full gap-0 sm:max-w-lg">
        {current && (
          <>
            <SheetHeader className="border-b">
              <div className="flex flex-wrap items-center gap-2">
                <SheetTitle className="text-lg">
                  <bdi>{l(current.planName, current.planNameAr)}</bdi>
                </SheetTitle>
                <MembershipStateBadge state={current.state} />
              </div>
              <SheetDescription>
                <Link
                  href={`/dashboard/members/${current.memberId}`}
                  className="inline-flex items-center gap-1.5 hover:underline"
                >
                  <UserRound className="size-3.5" /> <bdi>{current.memberName}</bdi>
                </Link>
              </SheetDescription>
            </SheetHeader>

            <div className="flex-1 space-y-6 overflow-y-auto p-4">
              <div className="grid grid-cols-2 gap-3">
                {[
                  { label: t("starts"), value: f.date(current.startDate) },
                  { label: t("ends"), value: f.date(current.endDate) },
                  { label: t("price"), value: f.money(current.pricePaid) },
                  { label: t("length"), value: f.duration(current.durationDays) },
                  ...(current.amountDue > 0 && current.state !== "Cancelled"
                    ? [{ label: t("due"), value: f.money(current.amountDue), due: true }]
                    : []),
                ].map((tile) => (
                  <div
                    key={tile.label}
                    className={cn(
                      "rounded-xl border bg-muted/30 p-3",
                      "due" in tile && "border-amber-500/40 bg-amber-500/10",
                    )}
                  >
                    <p className="text-xs text-muted-foreground">{tile.label}</p>
                    <p className="mt-0.5 font-semibold tabular-nums">{tile.value}</p>
                  </div>
                ))}
              </div>

              {current.frozenUntil && (
                <p className="flex items-center gap-2 rounded-lg border border-info/30 bg-info/10 p-3 text-sm text-foreground">
                  <Snowflake className="size-4 text-info" />{" "}
                  {t("frozenUntil", { date: f.date(current.frozenUntil) })}
                </p>
              )}
              {current.state === "Cancelled" && (
                <p className="rounded-lg bg-destructive/10 p-3 text-sm text-destructive">
                  {cancelledText(current)}
                </p>
              )}

              {actions && <div className="flex flex-wrap gap-2">{actions}</div>}

              {details.isError ? (
                <QueryError
                  title={t("loadError")}
                  error={details.error}
                  onRetry={() => void details.refetch()}
                  retrying={details.isFetching}
                />
              ) : !details.data ? (
                <div className="space-y-2">
                  <Skeleton className="h-5 w-32" />
                  <Skeleton className="h-14 w-full" />
                  <Skeleton className="h-14 w-full" />
                </div>
              ) : (
                <>
                  <Section icon={Receipt} title={t("payments")}>
                    <ul className="divide-y rounded-lg border">
                      {details.data.payments.map((payment) => (
                        <li
                          key={payment.id}
                          className="flex items-center justify-between gap-3 p-3 text-sm"
                        >
                          <div>
                            <Badge variant="outline" className={PAYMENT_TYPE_STYLE[payment.type]}>
                              {tEnums(`PaymentType.${payment.type}`)}
                            </Badge>
                            <p className="mt-1 text-xs text-muted-foreground">
                              {f.dateTime(payment.paidAt)} ·{" "}
                              {tEnums(`PaymentMethod.${payment.method}`)}
                              {payment.receivedBy &&
                                ` · ${t("receivedBy", { name: isolate(payment.receivedBy) })}`}
                            </p>
                            {payment.reference && (
                              <PaymentReference reference={payment.reference} />
                            )}
                          </div>
                          <span
                            className={cn(
                              "font-semibold tabular-nums",
                              payment.type === "Refund" && "text-destructive",
                            )}
                          >
                            {payment.type === "Refund" ? "−" : ""}
                            {f.money(payment.amount)}
                          </span>
                        </li>
                      ))}
                    </ul>
                  </Section>

                  <Section
                    icon={CalendarRange}
                    title={t("freezes", { used: f.days(current.totalFrozenDays) })}
                  >
                    {details.data.freezes.length === 0 ? (
                      <p className="text-sm text-muted-foreground">{t("neverFrozen")}</p>
                    ) : (
                      <ul className="divide-y rounded-lg border">
                        {details.data.freezes.map((freeze) => (
                          <li key={freeze.id} className="p-3 text-sm">
                            <p className="font-medium">
                              {tCols("dateRange", {
                                start: f.date(freeze.startDate),
                                end: f.date(freeze.endedEarlyAt ?? freeze.endDate),
                              })}
                              <span className="ms-2 text-xs font-normal text-muted-foreground">
                                {freeze.endedEarlyAt
                                  ? t("endedEarly", {
                                      used: f.days(usedDays(freeze.startDate, freeze.endedEarlyAt)),
                                      total: f.number(freeze.days),
                                    })
                                  : f.days(freeze.days)}
                              </span>
                            </p>
                            {freeze.reason && (
                              <p dir="auto" className="text-xs text-muted-foreground">
                                {freeze.reason}
                              </p>
                            )}
                          </li>
                        ))}
                      </ul>
                    )}
                  </Section>
                </>
              )}

              <Button variant="outline" className="w-full" asChild>
                <Link href={`/dashboard/members/${current.memberId}?tab=memberships`}>
                  {t("openProfile")}
                </Link>
              </Button>
            </div>
          </>
        )}
      </SheetContent>
    </Sheet>
  );
}
