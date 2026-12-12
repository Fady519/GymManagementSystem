import type { Metadata } from "next";
import { hasLocale } from "next-intl";
import { getTranslations } from "next-intl/server";
import { routing } from "@/i18n/routing";
import {
  getActivePlans,
  getCopyrightYear,
  getGymSettings,
  getPrograms,
  getPublicStats,
  getPublicTrainers,
  getUpcomingClasses,
} from "@/features/public-site/api";
import { AboutSection } from "@/features/public-site/components/about-section";
import { CoachesSection } from "@/features/public-site/components/coaches-section";
import { ContactSection } from "@/features/public-site/components/contact-section";
import { CtaBand } from "@/features/public-site/components/cta-band";
import { GymJsonLd } from "@/features/public-site/components/gym-json-ld";
import { HeroSection } from "@/features/public-site/components/hero-section";
import { HowItWorks } from "@/features/public-site/components/how-it-works";
import { PlansSection } from "@/features/public-site/components/plans-section";
import { ProgramsSection } from "@/features/public-site/components/programs-section";
import { ScheduleSection } from "@/features/public-site/components/schedule-section";
import { SiteFooter } from "@/features/public-site/components/site-footer";
import { SiteHeader } from "@/features/public-site/components/site-header";
import { absoluteImageUrl, heroImageSrc } from "@/lib/branding";

// Enough classes to fill the next 7 days of the schedule (the API allows up to 100 per page).
const SCHEDULE_LIMIT = 60;

export async function generateMetadata({ params }: PageProps<"/[locale]">): Promise<Metadata> {
  const { locale: requested } = await params;
  const locale = hasLocale(routing.locales, requested) ? requested : routing.defaultLocale;
  const t = await getTranslations({ locale, namespace: "Metadata" });
  const tCommon = await getTranslations({ locale, namespace: "Common" });
  const path = locale === "ar" ? "/ar" : "/";

  // Name and tagline come from the gym settings (cached), so the link previews follow the dashboard.
  const settings = await getGymSettings();
  const gym = settings?.gymName ?? tCommon("brand");
  const tagline = (locale === "ar" ? settings?.taglineAr : settings?.taglineEn) ?? null;
  const title = tagline ? `${gym} | ${tagline}` : t("title", { gym });
  const description = t("description", { gym });
  // The hero image (uploaded in the settings, or the built-in one) as an absolute link.
  const ogImage = absoluteImageUrl(heroImageSrc(settings));

  return {
    // "absolute" skips the "%s | <gym>" template from the layout (the title already has the name).
    title: { absolute: title },
    description,
    // Tells Google the English and Arabic pages are the same page in two languages.
    alternates: {
      canonical: path,
      languages: { en: "/", ar: "/ar", "x-default": "/" },
    },
    openGraph: {
      type: "website",
      url: path,
      siteName: gym,
      title,
      description,
      locale: locale === "ar" ? "ar_EG" : "en_US",
      alternateLocale: locale === "ar" ? "en_US" : "ar_EG",
      images: [
        // The built-in photo's size is known; an uploaded image can be any size, so it's left out.
        settings?.heroImageUrl
          ? { url: ogImage, alt: gym }
          : { url: ogImage, width: 358, height: 542, alt: gym },
      ],
    },
    twitter: {
      card: "summary_large_image",
      title,
      description,
      images: [ogImage],
    },
  };
}

/**
 * The public home page: a Server Component. All data is loaded on the server, in parallel,
 * from cached fetchers (see features/public-site/api.ts), so the page arrives as ready HTML
 * (fast and good for SEO) and refreshes itself about once a minute when the admin changes something.
 * Every section copes with missing data on its own, so one failing endpoint never breaks the page.
 */
export default async function HomePage({ params }: PageProps<"/[locale]">) {
  const { locale } = await params;

  const [gym, stats, plans, programs, trainers, sessions, year] = await Promise.all([
    getGymSettings(),
    getPublicStats(),
    getActivePlans(),
    getPrograms(),
    getPublicTrainers(),
    getUpcomingClasses(SCHEDULE_LIMIT),
    getCopyrightYear(),
  ]);

  return (
    <div className="flex flex-1 flex-col">
      {gym && <GymJsonLd gym={gym} plans={plans} locale={locale} />}
      <SiteHeader />
      <main className="flex-1">
        <HeroSection stats={stats} gym={gym} />
        <AboutSection gym={gym} />
        <PlansSection plans={plans} />
        <ProgramsSection programs={programs} trainers={trainers} />
        <ScheduleSection sessions={sessions} />
        <CoachesSection trainers={trainers} />
        <HowItWorks rules={gym?.rules ?? null} />
        <ContactSection gym={gym} />
        <CtaBand whatsApp={gym?.whatsApp ?? null} />
      </main>
      <SiteFooter gym={gym} year={year} />
    </div>
  );
}
