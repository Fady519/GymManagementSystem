import { Suspense } from "react";
import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { FormSkeleton } from "@/features/auth/components/form-skeleton";
import { LoginForm } from "@/features/auth/components/login-form";
import { LoginNotice } from "@/features/auth/components/login-notice";
import { SignedInGate } from "@/features/auth/components/signed-in-gate";
import { getGymSettings } from "@/features/public-site/api";

export async function generateMetadata(): Promise<Metadata> {
  const [t, tCommon, settings] = await Promise.all([
    getTranslations("Auth.login"),
    getTranslations("Common"),
    getGymSettings(),
  ]);
  const gym = settings?.gymName ?? tCommon("brand");
  return { title: t("metaTitle"), description: t("metaDescription", { gym }) };
}

export default function LoginPage() {
  return (
    // The notice and the form read the URL (?expired=1, ?next=, ?email=), known only in the browser.
    // Already signed in? The gate asks to sign out first instead of keeping that session silently.
    <Suspense fallback={<FormSkeleton fields={2} />}>
      <SignedInGate mode="confirm" fields={2}>
        <LoginNotice />
        <LoginForm />
      </SignedInGate>
    </Suspense>
  );
}
