import Image from "next/image";
import { ArrowRight, CalendarDays } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { localized } from "@/features/public-site/localized";
import { CountUp } from "@/features/public-site/components/count-up";
import { OpenNowBadge } from "@/features/public-site/components/open-now-badge";
import { heroImageSrc, isUploadedImage } from "@/lib/branding";
import type { GymSettingsResponse, PublicStatsResponse } from "@/types";

/**
 * Headline, call-to-action buttons and the live numbers from GET /api/public/stats.
 * Tagline, title and subtitle come from Gym settings (page language first, then the other
 * language, then a neutral default message).
 */
export function HeroSection({
  stats,
  gym,
}: {
  stats: PublicStatsResponse | null;
  gym: GymSettingsResponse | null;
}) {
  const t = useTranslations("Home");
  const tCommon = useTranslations("Common");
  const locale = useLocale();
  const name = gym?.gymName ?? tCommon("brand");
  const tagline = localized(locale, gym?.taglineEn, gym?.taglineAr);
  const title = localized(locale, gym?.heroTitleEn, gym?.heroTitleAr);
  const subtitle = localized(locale, gym?.heroSubtitleEn, gym?.heroSubtitleAr);
  const heroImage = heroImageSrc(gym);

  // Only numbers that are worth showing: a brand-new gym with 0 members simply hides that tile.
  const tiles = stats
    ? [
        { key: "members", value: stats.activeMembers, label: t("stats.activeMembers") },
        { key: "coaches", value: stats.trainers, label: t("stats.coaches") },
        { key: "classes", value: stats.classesThisWeek, label: t("stats.classesThisWeek") },
      ].filter((tile) => tile.value > 0)
    : [];

  return (
    <section className="relative overflow-hidden">
      {/* Soft brand-colored glow behind the hero. */}
      <div
        aria-hidden
        className="pointer-events-none absolute inset-x-0 -top-40 -z-10 mx-auto h-[28rem] max-w-4xl rounded-full bg-primary/15 blur-3xl"
      />
      <div className="mx-auto grid max-w-6xl items-center gap-10 px-4 py-14 md:grid-cols-[1.2fr_1fr] md:py-20">
        <div className="space-y-7">
          {gym && <OpenNowBadge hours={gym} />}
          <p className="text-sm font-semibold tracking-widest text-primary uppercase">
            {tagline ?? t("hero.eyebrow")}
          </p>
          <h1 className="text-4xl leading-tight font-extrabold tracking-tight text-balance sm:text-5xl lg:text-6xl">
            {title ??
              t.rich("hero.title", {
                gym: name,
                highlight: (chunks) => <span className="text-primary">{chunks}</span>,
              })}
          </h1>
          <p className="max-w-xl text-lg text-pretty whitespace-pre-line text-muted-foreground">
            {subtitle ?? t("hero.subtitle")}
          </p>
          <div className="flex flex-wrap gap-3">
            <Button size="lg" asChild>
              <a href="#memberships">
                {t("hero.ctaPrimary")} <ArrowRight className="rtl:rotate-180" />
              </a>
            </Button>
            <Button size="lg" variant="outline" asChild>
              <a href="#schedule">
                <CalendarDays /> {t("hero.ctaSecondary")}
              </a>
            </Button>
          </div>

          {/* On tablets (md) the hero splits into text + photo, so the text column is narrow again:
              2 tiles per row there, and 4 per row once there is room (lg). */}
          {(tiles.length > 0 || stats?.fromMonthlyPrice) && (
            <dl className="grid max-w-xl grid-cols-2 gap-x-6 gap-y-4 border-t pt-6 sm:grid-cols-4 md:grid-cols-2 lg:grid-cols-4">
              {tiles.map((tile) => (
                <div key={tile.key}>
                  <dt className="text-xs text-muted-foreground">{tile.label}</dt>
                  <dd className="text-2xl font-bold">
                    <CountUp value={tile.value} />
                  </dd>
                </div>
              ))}
              {stats?.fromMonthlyPrice != null && (
                <div>
                  <dt className="text-xs text-muted-foreground">{t("stats.fromPrice")}</dt>
                  <dd className="text-2xl font-bold">
                    <CountUp value={stats.fromMonthlyPrice} money />
                    <span className="text-sm font-medium text-muted-foreground">
                      {t("stats.perMonth")}
                    </span>
                  </dd>
                </div>
              )}
            </dl>
          )}
        </div>

        <div className="relative mx-auto hidden w-full max-w-sm md:block">
          <div className="absolute inset-0 translate-x-4 translate-y-4 rounded-3xl bg-primary/20 rtl:-translate-x-4" />
          <div className="relative overflow-hidden rounded-3xl bg-primary shadow-2xl shadow-primary/30">
            {/* Uploaded images can have any shape: the frame keeps the built-in photo's 358×542
                proportions and the image fills it (object-cover). */}
            <Image
              src={heroImage}
              alt={t("hero.imageAlt")}
              width={358}
              height={542}
              unoptimized={isUploadedImage(heroImage)}
              className="aspect-[358/542] h-auto w-full object-cover"
              priority
            />
          </div>
        </div>
      </div>
    </section>
  );
}
