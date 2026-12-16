"use client";

import { useTranslations } from "next-intl";
import type { PaymentRequestResponse } from "@/features/payment-requests/types";
import { useFormat } from "@/hooks/use-format";
import { useGymTime } from "@/hooks/use-gym-time";
import { useNow } from "@/hooks/use-now";
import { cn } from "@/lib/utils";

type RequestStartProps = {
  request: Pick<
    PaymentRequestResponse,
    "status" | "requestedStartDate" | "startsOn" | "membershipStartsAt"
  >;
  /** Staff see "will start today when approved" for a date that has passed; members a friendlier text. */
  audience: "staff" | "member";
  className?: string;
};

/**
 * When the membership of a payment request starts (requestedStartDate / startsOn, plain gym-local
 * days):
 * - approved: the start of the membership it created ("Starts on 23 Dec" / "Started on 1 Dec");
 * - waiting: the requested day, "as soon as it's approved" when none was picked, or (when the
 *   requested day has passed) that it will start on the day it's approved;
 * - rejected / cancelled / failed: the requested day, if any.
 */
export function RequestStart({ request, audience, className }: RequestStartProps) {
  const t = useTranslations("StartDate.request");
  const f = useFormat();
  const gt = useGymTime();
  const now = useNow();
  // Null on the server and during hydration: the "passed" check waits for the clock.
  const today = now ? gt.today(now) : null;
  const requested = request.requestedStartDate;

  let text: string | null;
  let warn = false;
  if (request.status === "Approved") {
    const startsOn =
      request.startsOn ??
      (request.membershipStartsAt ? gt.dayKey(request.membershipStartsAt) : null);
    text = !startsOn
      ? null
      : today !== null && startsOn <= today
        ? t("started", { date: f.plainDate(startsOn) })
        : t("startsOn", { date: f.plainDate(startsOn) });
  } else if (request.status === "PendingReview" || request.status === "AwaitingPayment") {
    if (!requested) text = t("asap");
    else if (today !== null && requested < today) {
      warn = audience === "staff";
      text = t(audience === "staff" ? "requestedPastStaff" : "requestedPastMember", {
        date: f.plainDate(requested),
      });
    } else text = t("startsOn", { date: f.plainDate(requested) });
  } else {
    text = requested ? t("requested", { date: f.plainDate(requested) }) : null;
  }

  if (!text) return null;
  return (
    <span
      data-testid="request-start"
      className={cn("text-xs", warn ? "text-warning" : "text-muted-foreground", className)}
    >
      {text}
    </span>
  );
}
