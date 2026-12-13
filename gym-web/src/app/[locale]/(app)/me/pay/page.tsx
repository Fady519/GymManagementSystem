import { Suspense } from "react";
import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { LoadingScreen } from "@/components/shared/loading-screen";
import { PayForPlan } from "@/features/payment-requests/components/pay-for-plan";

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("PayForPlan");
  return { title: t("title") };
}

// Rendered only in the browser after the session is restored (see the (app) layout).
export const instant = false;

export default function PayForPlanPage() {
  // Suspense is required because the page reads ?plan= from the URL (useSearchParams).
  return (
    <Suspense fallback={<LoadingScreen />}>
      <PayForPlan />
    </Suspense>
  );
}
