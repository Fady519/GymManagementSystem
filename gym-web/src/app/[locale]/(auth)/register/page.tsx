import { Suspense } from "react";
import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { FormSkeleton } from "@/features/auth/components/form-skeleton";
import { RegisterForm } from "@/features/auth/components/register-form";
import { SignedInGate } from "@/features/auth/components/signed-in-gate";
import { getGymSettings } from "@/features/public-site/api";

export async function generateMetadata(): Promise<Metadata> {
  const [t, tCommon, settings] = await Promise.all([
    getTranslations("Auth.register"),
    getTranslations("Common"),
    getGymSettings(),
  ]);
  const gym = settings?.gymName ?? tCommon("brand");
  return { title: t("metaTitle"), description: t("metaDescription", { gym }) };
}

export default function RegisterPage() {
  return (
    // Already signed in (e.g. an admin opening the sign-up page)? Sign out first, explicitly.
    <Suspense fallback={<FormSkeleton fields={6} />}>
      <SignedInGate mode="confirm" fields={6}>
        <RegisterForm />
      </SignedInGate>
    </Suspense>
  );
}
