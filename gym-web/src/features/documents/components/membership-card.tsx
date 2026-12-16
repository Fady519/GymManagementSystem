"use client";

import Image from "next/image";
import { useLocale, useTranslations } from "next-intl";
import { QRCodeSVG } from "qrcode.react";
import { MembershipStateBadge } from "@/components/shared/membership-state-badge";
import { MemberAvatar } from "@/features/members/components/member-avatar";
import { localized } from "@/lib/localized";
import { useFormat } from "@/hooks/use-format";
import { isolate } from "@/lib/bidi";
import { cn } from "@/lib/utils";
import type { MembershipCardResponse } from "@/types";

/** Shown when the gym hasn't uploaded its own logo yet. */
export const DEFAULT_LOGO = "/images/logo.jpg";

/**
 * The membership card at the real size of a bank card (ISO ID-1, 85.6 × 54 mm). Every size inside
 * is in mm so the printed card is exact; on screen the caller may enlarge it with CSS zoom.
 * Colours are kept when printing (print-exact); the QR code is always black on white.
 */
export function MembershipCard({
  card,
  className,
}: {
  card: MembershipCardResponse;
  className?: string;
}) {
  const t = useTranslations("Documents.card");
  const locale = useLocale();
  const f = useFormat();
  const plan = localized(locale, card.planName, card.planNameAr);

  return (
    <article
      aria-label={t("label", { name: isolate(card.memberName) })}
      className={cn(
        "flex h-[54mm] w-[85.6mm] shrink-0 flex-col overflow-hidden rounded-[3mm] border bg-card text-card-foreground shadow-md print-exact print:shadow-none",
        className,
      )}
    >
      {/* Gym band */}
      <div className="flex h-[11mm] shrink-0 items-center gap-[2mm] bg-primary px-[3.5mm] text-primary-foreground">
        <Image
          src={card.gym.logoUrl || DEFAULT_LOGO}
          alt=""
          width={64}
          height={64}
          unoptimized
          className="size-[7.5mm] shrink-0 rounded-[1.2mm] bg-white object-contain p-[0.4mm]"
        />
        <p className="min-w-0 flex-1 truncate text-[3.4mm] leading-tight font-extrabold tracking-tight uppercase">
          <bdi>{card.gym.gymName}</bdi>
        </p>
        <p className="shrink-0 text-[2.1mm] font-semibold tracking-wider uppercase opacity-80">
          {t("title")}
        </p>
      </div>

      {/* Member + QR */}
      <div className="flex min-h-0 flex-1 gap-[3mm] p-[3mm]">
        <div className="flex min-w-0 flex-1 flex-col justify-between">
          <div className="flex min-w-0 items-center gap-[2.5mm]">
            <MemberAvatar
              name={card.memberName}
              photoUrl={card.photoUrl}
              className="size-[13mm] shrink-0 ring-[0.4mm] ring-primary/30"
              fallbackClassName="text-[4.5mm]"
            />
            <div className="min-w-0">
              <p className="line-clamp-2 text-[3.4mm] leading-tight font-bold break-words">
                <bdi>{card.memberName}</bdi>
              </p>
              <p className="mt-[0.6mm] font-mono text-[2.6mm] font-semibold tracking-wider text-muted-foreground">
                <span dir="ltr">{card.memberNumber}</span>
              </p>
            </div>
          </div>

          <dl className="space-y-[0.8mm] text-[2.4mm] leading-tight">
            <div className="flex min-w-0 gap-[1.2mm]">
              <dt className="shrink-0 text-muted-foreground">{t("plan")}</dt>
              <dd className="min-w-0 truncate font-semibold">
                {plan ? <bdi>{plan}</bdi> : t("noPlan")}
              </dd>
            </div>
            {card.membershipState === "Upcoming" && card.membershipStartDate && (
              <div className="flex min-w-0 gap-[1.2mm]">
                <dt className="shrink-0 text-muted-foreground">{t("startsOn")}</dt>
                <dd className="min-w-0 truncate font-semibold">
                  {f.date(card.membershipStartDate)}
                </dd>
              </div>
            )}
            <div className="flex min-w-0 gap-[1.2mm]">
              <dt className="shrink-0 text-muted-foreground">{t("validUntil")}</dt>
              <dd className="min-w-0 truncate font-semibold">
                {card.membershipEndDate ? f.date(card.membershipEndDate) : "—"}
              </dd>
            </div>
            <div>
              <MembershipStateBadge
                kind="member"
                state={card.membershipState}
                className="h-auto rounded-[1mm] px-[1.5mm] py-[0.3mm] text-[2.2mm]"
              />
            </div>
          </dl>
        </div>

        <div className="flex shrink-0 flex-col items-center justify-center gap-[0.8mm]">
          {/* Always black on white (in dark mode too): scanners read high contrast best. */}
          <div className="rounded-[1.2mm] bg-white p-[1mm] ring-1 ring-border">
            <QRCodeSVG
              value={card.checkInCode}
              size={256}
              level="M"
              marginSize={0}
              role="img"
              aria-label={t("qrLabel")}
              style={{ width: "23mm", height: "23mm", display: "block" }}
            />
          </div>
          <p
            dir="ltr"
            className="max-w-[25mm] truncate font-mono text-[1.9mm] font-semibold tracking-wider text-muted-foreground"
          >
            {card.checkInCode}
          </p>
        </div>
      </div>
    </article>
  );
}
