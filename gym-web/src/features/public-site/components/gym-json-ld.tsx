import { SITE_URL } from "@/lib/site";
import { absoluteImageUrl, heroImageSrc, logoSrc } from "@/lib/branding";
import { localized } from "@/features/public-site/localized";
import { groupWeek, toHHmm } from "@/features/public-site/hours";
import type { GymSettingsResponse, PlanResponse } from "@/types";

/**
 * Structured data (schema.org HealthClub) so Google can show the gym's address, phone and opening
 * hours directly in search results. Everything comes from Gym settings and the active plans.
 */
export function GymJsonLd({
  gym,
  plans,
  locale,
}: {
  gym: GymSettingsResponse;
  plans: PlanResponse[] | null;
  locale: string;
}) {
  const prices = (plans ?? []).map((p) => p.price);

  // One entry per run of days with the same hours (closed days are simply left out).
  const openingHours = groupWeek(gym)
    .filter((group) => group.hours !== null)
    .map((group) => ({
      "@type": "OpeningHoursSpecification",
      dayOfWeek: group.days.map((day) => `https://schema.org/${day}`),
      opens: group.hours!.opens,
      closes: group.hours!.closes,
    }));

  // Holidays and other special periods. Google's convention for "closed": opens = closes = 00:00.
  const specialHours = gym.specialHours.map((special) => ({
    "@type": "OpeningHoursSpecification",
    name: localized(locale, special.labelEn, special.labelAr) ?? undefined,
    validFrom: special.startDate,
    validThrough: special.endDate,
    opens: special.opensAt ? toHHmm(special.opensAt) : "00:00",
    closes: special.closesAt ? toHHmm(special.closesAt) : "00:00",
  }));

  const data = {
    "@context": "https://schema.org",
    "@type": "HealthClub",
    name: gym.gymName,
    description: localized(locale, gym.aboutEn, gym.aboutAr) ?? undefined,
    url: locale === "ar" ? `${SITE_URL}/ar` : SITE_URL,
    image: absoluteImageUrl(heroImageSrc(gym)),
    logo: absoluteImageUrl(logoSrc(gym)),
    telephone: gym.phone,
    email: gym.email,
    address: {
      "@type": "PostalAddress",
      streetAddress: gym.address, // one value, exactly as the admin typed it
      addressCountry: "EG",
    },
    hasMap: gym.mapUrl ?? undefined,
    openingHoursSpecification: openingHours,
    specialOpeningHoursSpecification: specialHours.length > 0 ? specialHours : undefined,
    priceRange:
      prices.length > 0 ? `EGP ${Math.min(...prices)} - ${Math.max(...prices)}` : undefined,
    sameAs: [gym.facebookUrl, gym.instagramUrl].filter(Boolean),
  };

  return (
    <script
      type="application/ld+json"
      // JSON.stringify output is safe here once "<" is escaped (stops a "</script>" in the data).
      dangerouslySetInnerHTML={{ __html: JSON.stringify(data).replace(/</g, "\\u003c") }}
    />
  );
}
