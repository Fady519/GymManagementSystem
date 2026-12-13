import { Suspense } from "react";
import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { LoadingScreen } from "@/components/shared/loading-screen";
import { MyPaymentRequests } from "@/features/payment-requests/components/my-payment-requests";

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("PayForPlan.requests");
  return { title: t("title") };
}

// Rendered only in the browser after the session is restored (see the (app) layout).
export const instant = false;

export default function MyPaymentRequestsPage() {
  // Suspense is required because the page reads ?status= from the URL (useSearchParams).
  return (
    <Suspense fallback={<LoadingScreen />}>
      <MyPaymentRequests />
    </Suspense>
  );
}
