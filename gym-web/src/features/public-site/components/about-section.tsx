import { useLocale, useTranslations } from "next-intl";
import { localized } from "@/features/public-site/localized";
import { Section } from "@/features/public-site/components/section";
import type { GymSettingsResponse } from "@/types";

/**
 * "About the gym": the About text saved in Gym settings (page language first, then the other one).
 * Hidden when the admin hasn't written one in either language.
 */
export function AboutSection({ gym }: { gym: GymSettingsResponse | null }) {
  const t = useTranslations("Home.about");
  const locale = useLocale();
  const about = localized(locale, gym?.aboutEn, gym?.aboutAr);
  if (!gym || !about) return null;

  return (
    <Section id="about" title={t("title", { gym: gym.gymName })}>
      {/* dir="auto": the fallback text may be in the other language. */}
      <p
        dir="auto"
        className="max-w-3xl text-lg leading-relaxed text-pretty whitespace-pre-line text-muted-foreground"
      >
        {about}
      </p>
    </Section>
  );
}
