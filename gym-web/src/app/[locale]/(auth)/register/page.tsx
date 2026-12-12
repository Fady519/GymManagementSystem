import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { RegisterForm } from "@/features/auth/components/register-form";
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
  return <RegisterForm />;
}
