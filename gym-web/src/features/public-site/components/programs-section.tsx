import { Activity, Dumbbell, Flame, HeartPulse, Medal, Swords, Users } from "lucide-react";
import { useFormatter, useLocale, useTranslations } from "next-intl";
import {
  Section,
  SectionEmpty,
  SectionUnavailable,
} from "@/features/public-site/components/section";
import { localized, localizedText } from "@/lib/localized";
import type { CategoryResponse, PublicTrainerResponse } from "@/types";

// Decorative icons, given to the programs in turn (program names come from the database).
const ICONS = [Dumbbell, HeartPulse, Swords, Flame, Activity, Medal];

/** Training programs (GET /api/categories) and the coaches who lead each one. */
export function ProgramsSection({
  programs,
  trainers,
}: {
  programs: CategoryResponse[] | null;
  trainers: PublicTrainerResponse[] | null;
}) {
  const t = useTranslations("Home.programs");
  const format = useFormatter();
  const locale = useLocale();

  return (
    <Section id="programs" title={t("title")} subtitle={t("subtitle")}>
      {programs === null ? (
        <SectionUnavailable />
      ) : programs.length === 0 ? (
        <SectionEmpty>{t("empty")}</SectionEmpty>
      ) : (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {programs.map((program, index) => {
            const Icon = ICONS[index % ICONS.length];
            // Names and descriptions in the page language, falling back to the other language.
            const description = localized(locale, program.description, program.descriptionAr);
            const coaches = (trainers ?? [])
              // Coaches carry their program's English name (always set), so match on that.
              .filter((trainer) => trainer.categoryName === program.name)
              .map((trainer) => trainer.name);

            return (
              <li
                key={program.id}
                className="group flex flex-col gap-4 rounded-2xl border bg-card p-6 transition-all hover:-translate-y-1 hover:border-primary/50 hover:shadow-lg"
              >
                <span className="flex size-12 items-center justify-center rounded-xl bg-primary/10 text-primary transition-colors group-hover:bg-primary group-hover:text-primary-foreground">
                  <Icon className="size-6" />
                </span>
                <div className="space-y-1">
                  <h3 className="text-lg font-semibold">
                    {localizedText(locale, program.name, program.nameAr)}
                  </h3>
                  <p className="flex items-center gap-1.5 text-sm text-muted-foreground">
                    <Users className="size-4" />
                    {t("coaches", { count: program.trainersCount })}
                  </p>
                </div>
                {description && (
                  <p dir="auto" className="line-clamp-3 text-sm text-pretty text-muted-foreground">
                    {description}
                  </p>
                )}
                {coaches.length > 0 && (
                  <p className="mt-auto border-t pt-3 text-sm text-muted-foreground">
                    {/* "Led by Karim Adel and Salma Ibrahim" / "بقيادة كريم عادل وسلمى إبراهيم" */}
                    {t("ledBy", { names: format.list(coaches, { type: "conjunction" }) })}
                  </p>
                )}
              </li>
            );
          })}
        </ul>
      )}
    </Section>
  );
}
