import { CalendarCheck } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Avatar, AvatarFallback, AvatarImage } from "@/components/ui/avatar";
import { Badge } from "@/components/ui/badge";
import { initialsOf } from "@/lib/format";
import { localized, localizedText } from "@/lib/localized";
import {
  Section,
  SectionEmpty,
  SectionUnavailable,
} from "@/features/public-site/components/section";
import type { PublicTrainerResponse } from "@/types";

const MAX_COACHES = 8;

/**
 * The coaching team (GET /api/public/trainers: name, program, photo and short bio; no private data).
 * The photo is a "/uploads/..." path that next.config.ts forwards to the API (same as member photos);
 * the initials show when there is no photo or it fails to load.
 */
export function CoachesSection({ trainers }: { trainers: PublicTrainerResponse[] | null }) {
  const t = useTranslations("Home.coaches");
  const locale = useLocale();

  return (
    <Section id="coaches" title={t("title")} subtitle={t("subtitle")}>
      {trainers === null ? (
        <SectionUnavailable />
      ) : trainers.length === 0 ? (
        <SectionEmpty>{t("empty")}</SectionEmpty>
      ) : (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {trainers.slice(0, MAX_COACHES).map((trainer) => {
            const bio = localized(locale, trainer.bioEn, trainer.bioAr);
            return (
              <li
                key={trainer.id}
                className="flex flex-col items-center gap-3 rounded-2xl border bg-card p-6 text-center transition-all hover:-translate-y-1 hover:shadow-lg"
              >
                <Avatar className="size-20 shadow-md shadow-primary/20">
                  {/* alt="": the name is the heading right below, so screen readers don't hear it twice. */}
                  {trainer.photoUrl && (
                    <AvatarImage src={trainer.photoUrl} alt="" className="object-cover" />
                  )}
                  <AvatarFallback
                    aria-hidden
                    className="bg-gradient-to-br from-primary to-primary/60 text-2xl font-bold text-primary-foreground"
                  >
                    {initialsOf(trainer.name)}
                  </AvatarFallback>
                </Avatar>
                <div className="space-y-1.5">
                  <h3 className="font-semibold">{trainer.name}</h3>
                  {/* The coach's program (same name as in the Programs section). */}
                  <Badge variant="secondary">
                    {localizedText(locale, trainer.categoryName, trainer.categoryNameAr)}
                  </Badge>
                </div>
                {bio && (
                  <p
                    dir="auto"
                    className="line-clamp-3 text-sm text-pretty text-muted-foreground"
                    title={bio}
                  >
                    {bio}
                  </p>
                )}
                <p className="mt-auto flex items-center gap-1.5 text-sm text-muted-foreground">
                  <CalendarCheck className="size-4" />
                  {t("upcoming", { count: trainer.upcomingClasses })}
                </p>
              </li>
            );
          })}
        </ul>
      )}
    </Section>
  );
}
