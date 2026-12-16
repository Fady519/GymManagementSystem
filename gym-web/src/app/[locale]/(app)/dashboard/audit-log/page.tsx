import { Suspense } from "react";
import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { TablePageSkeleton } from "@/components/data-table/table-page-skeleton";
import { AuditLogAdmin } from "@/features/audit-log/components/audit-log-admin";

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("AuditLog");
  return { title: t("title") };
}

// Rendered only in the browser after the session is restored (see the (app) layout).
export const instant = false;

/** Sensitive staff actions. Super admin only: AppShell sends a normal Admin back to /dashboard. */
export default function AuditLogPage() {
  // Suspense is required because the page reads the URL's search params (useSearchParams).
  return (
    <Suspense fallback={<TablePageSkeleton />}>
      <AuditLogAdmin />
    </Suspense>
  );
}
