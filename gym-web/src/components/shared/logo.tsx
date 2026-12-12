"use client";

import Image from "next/image";
import { useTranslations } from "next-intl";
import { useGymName } from "@/features/gym/gym-context";
import { Link } from "@/i18n/navigation";

/** The gym's logo + its name from the settings. Links to the home page. */
export function Logo() {
  const t = useTranslations("Common");
  const gym = useGymName();

  return (
    <Link href="/" className="flex items-center gap-2" aria-label={t("logoLabel", { gym })}>
      <Image
        src="/images/logo.jpg"
        alt=""
        width={44}
        height={44}
        className="rounded-md bg-white p-0.5"
        priority
      />
      <span className="text-lg font-extrabold tracking-tight text-primary uppercase">{gym}</span>
    </Link>
  );
}
