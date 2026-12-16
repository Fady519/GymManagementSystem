"use client";

import { useCallback, useEffect, useState } from "react";
import {
  Ban,
  CalendarCheck,
  CalendarX,
  CircleAlert,
  CircleCheck,
  Hourglass,
  ReceiptText,
  UserPlus,
  type LucideIcon,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { useFormat } from "@/hooks/use-format";
import { PAYMENT_METHODS, usePaymentLabels } from "@/features/payments/payment-meta";
import type { LiveNotification, NotificationType } from "@/features/notifications/types";
import { isolate } from "@/lib/bidi";
import { intlLocale } from "@/lib/format";
import { useLocalized } from "@/lib/localized";
import type { PaymentMethod } from "@/types";

/** One icon and colour per kind of notification (theme tokens only). */
export const NOTIFICATION_ICON: Record<NotificationType, { icon: LucideIcon; className: string }> = {
  MemberRegistered: { icon: UserPlus, className: "bg-primary/10 text-primary" },
  PaymentRequestCreated: { icon: ReceiptText, className: "bg-primary/10 text-primary" },
  PaymentRequestCancelled: { icon: Ban, className: "bg-muted text-muted-foreground" },
  OnlinePaymentSucceeded: { icon: CircleCheck, className: "bg-success/10 text-success" },
  OnlinePaymentFailed: { icon: CircleAlert, className: "bg-destructive/10 text-destructive" },
  BookingCreated: { icon: CalendarCheck, className: "bg-primary/10 text-primary" },
  BookingCancelled: { icon: CalendarX, className: "bg-muted text-muted-foreground" },
  MembershipExpiringToday: { icon: Hourglass, className: "bg-warning/10 text-warning" },
};

function isPaymentMethod(value: string | null | undefined): value is PaymentMethod {
  return PAYMENT_METHODS.some((m) => m.value === value);
}

/**
 * Turns a notification into words in the page language: a short title ("New payment request") and a
 * sentence ("Sara Ali sent an InstaPay payment of EGP 450 for Monthly…"). Member names are shown as
 * typed (isolated, so they read correctly inside the other language); plan / class names use the
 * Arabic name on Arabic pages; amounts and dates use the shared formatters.
 */
export function useNotificationText() {
  const t = useTranslations("Notifications");
  const f = useFormat();
  const labels = usePaymentLabels();
  const l = useLocalized();

  return useCallback(
    (n: LiveNotification) => {
      const p = n.payload;
      const name = isolate(p.memberName?.trim() || t("someone"));
      const plan = isolate(l(p.planName, p.planNameAr) || t("aPlan"));
      const amountNumber = Number(p.amount);
      const amount = p.amount && Number.isFinite(amountNumber) ? f.money(amountNumber) : "—";
      const method = isPaymentMethod(p.method) ? labels.method(p.method) : (p.method ?? "");
      const category = isolate(l(p.category, p.categoryAr) || t("aClass"));
      const when = (iso: string | null | undefined) => {
        if (!iso) return "";
        const date = new Date(iso);
        return Number.isNaN(date.getTime()) ? "" : f.classTime(date);
      };

      const values = {
        name,
        plan,
        amount,
        method,
        category,
        time: when(p.start),
        reason: p.reason ?? "other",
      };
      return { title: t(`types.${n.type}`), body: t(`text.${n.type}`, values) };
    },
    [t, f, labels, l],
  );
}

/** A tick every `ms`, so relative times ("2 min ago") stay current while visible. */
export function useNow(ms = 30_000): number {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const id = setInterval(() => setNow(Date.now()), ms);
    return () => clearInterval(id);
  }, [ms]);
  return now;
}

/** "just now", "2 min ago", "3 hours ago", "yesterday"; older than a week: the date. */
export function useRelativeTime() {
  const locale = useLocale();
  const f = useFormat();
  return useCallback(
    (iso: string, now: number = Date.now()) => {
      const date = new Date(iso);
      if (Number.isNaN(date.getTime())) return "";
      const seconds = Math.round((date.getTime() - now) / 1000);
      const rtf = new Intl.RelativeTimeFormat(intlLocale(locale), {
        numeric: "auto",
        style: "short",
      });
      const abs = Math.abs(seconds);
      if (abs < 45) return rtf.format(0, "second");
      if (abs < 3_600) return rtf.format(Math.round(seconds / 60), "minute");
      if (abs < 86_400) return rtf.format(Math.round(seconds / 3_600), "hour");
      if (abs < 7 * 86_400) return rtf.format(Math.round(seconds / 86_400), "day");
      return f.date(date);
    },
    [locale, f],
  );
}

/**
 * The page a notification opens, only when it is one of our own staff pages (a relative path under
 * /dashboard). Anything else (an absolute URL, "//host", "javascript:") is ignored.
 */
export function safeNotificationLink(link: string | null | undefined): string | null {
  if (!link) return null;
  const trimmed = link.trim();
  if (!/^\/dashboard(?:[/?#]|$)/.test(trimmed)) return null;
  if (trimmed.includes("\\") || trimmed.startsWith("//")) return null;
  return trimmed;
}
