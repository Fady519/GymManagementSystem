import { Suspense } from "react";
import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { MemberCardPage } from "@/features/documents/components/card-page";

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("Documents.card");
  return { title: t("metaTitle") };
}

// Rendered only in the browser after the session is restored (see the (app) layout).
export const instant = false;

export default function MemberCardRoute() {
  // The client component reads the id with useParams.
  return (
    <Suspense>
      <MemberCardPage />
    </Suspense>
  );
}
