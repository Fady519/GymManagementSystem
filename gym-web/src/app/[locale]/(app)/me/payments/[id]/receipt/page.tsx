import { Suspense } from "react";
import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { MyPaymentReceiptPage } from "@/features/documents/components/receipt-page";

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("Documents.receipt");
  return { title: t("metaTitle") };
}

// Rendered only in the browser after the session is restored (see the (app) layout).
export const instant = false;

export default function MyPaymentReceiptRoute() {
  // The client component reads the id with useParams.
  return (
    <Suspense>
      <MyPaymentReceiptPage />
    </Suspense>
  );
}
