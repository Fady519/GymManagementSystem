import { Suspense } from "react";
import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { LoadingScreen } from "@/components/shared/loading-screen";
import { PaymentSandbox } from "@/features/payment-requests/components/payment-sandbox";

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("PayForPlan.sandbox");
  return { title: t("title") };
}

// Rendered only in the browser after the session is restored (see the (app) layout).
export const instant = false;

export default function PaymentSandboxPage() {
  // Suspense is required because the page reads ?ref= from the URL (useSearchParams).
  return (
    <Suspense fallback={<LoadingScreen />}>
      <PaymentSandbox />
    </Suspense>
  );
}
