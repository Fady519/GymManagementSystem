import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { ForgotPasswordForm } from "@/features/auth/components/forgot-password-form";
import { getGymSettings } from "@/features/public-site/api";

export async function generateMetadata(): Promise<Metadata> {
  const [t, tCommon, settings] = await Promise.all([
    getTranslations("Auth.forgot"),
    getTranslations("Common"),
    getGymSettings(),
  ]);
  const gym = settings?.gymName ?? tCommon("brand");
  return { title: t("metaTitle"), description: t("metaDescription", { gym }) };
}

export default function ForgotPasswordPage() {
  return <ForgotPasswordForm />;
}
