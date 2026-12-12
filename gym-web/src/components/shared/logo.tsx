"use client";

import Image from "next/image";
import { useTranslations } from "next-intl";
import { useGym, useGymName } from "@/features/gym/gym-context";
import { Link } from "@/i18n/navigation";
import { isUploadedImage, logoSrc } from "@/lib/branding";

/** The gym's logo (uploaded in the settings, or the built-in one) + its name. Links to the home page. */
export function Logo() {
  const t = useTranslations("Common");
  const gym = useGymName();
  const src = logoSrc(useGym());

  return (
    <Link href="/" className="flex items-center gap-2" aria-label={t("logoLabel", { gym })}>
      <Image
        src={src}
        alt=""
        width={44}
        height={44}
        unoptimized={isUploadedImage(src)}
        className="size-11 rounded-md bg-white object-contain p-0.5"
        priority
      />
      <span className="text-lg font-extrabold tracking-tight text-primary uppercase">{gym}</span>
    </Link>
  );
}
