import { Suspense } from "react";
import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { SetPasswordForm } from "@/features/auth/components/set-password-form";
import { FormSkeleton } from "@/features/auth/components/form-skeleton";
import { SignedInGate } from "@/features/auth/components/signed-in-gate";
import { getGymSettings } from "@/features/public-site/api";

export async function generateMetadata(): Promise<Metadata> {
  const [t, tCommon, settings] = await Promise.all([
    getTranslations("Auth.invite"),
    getTranslations("Common"),
    getGymSettings(),
  ]);
  const gym = settings?.gymName ?? tCommon("brand");
  return { title: t("metaTitle"), description: t("metaDescription", { gym }) };
}

/** Opened from the invitation email the gym sends to new staff and members: /set-password?email=...&token=... */
export default function SetPasswordPage() {
  return (
    <Suspense fallback={<FormSkeleton fields={2} />}>
      {/* The link is for the NEW person: whoever is signed in here (often the admin) is signed out first. */}
      <SignedInGate mode="invite" fields={2}>
        <SetPasswordForm mode="invite" />
      </SignedInGate>
    </Suspense>
  );
}
