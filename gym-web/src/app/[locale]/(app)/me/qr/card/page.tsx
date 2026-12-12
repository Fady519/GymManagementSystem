import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { MyCardPage } from "@/features/documents/components/card-page";

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("Documents.card");
  return { title: t("metaTitle") };
}

// Rendered only in the browser after the session is restored (see the (app) layout).
export const instant = false;

export default function MyCardRoute() {
  return <MyCardPage />;
}
