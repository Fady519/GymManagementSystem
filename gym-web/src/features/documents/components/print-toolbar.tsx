"use client";

import { ArrowLeft, Printer } from "lucide-react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { useRouter } from "@/i18n/navigation";

/**
 * The bar above a printable document (card, receipt): back, Print, and a hint that the print
 * dialog can also save a PDF. None of it is printed.
 */
export function PrintToolbar({
  backLabel,
  fallbackHref,
  printLabel,
  canPrint = true,
}: {
  backLabel: string;
  /** Where "back" goes when the page was opened directly (no history to go back to). */
  fallbackHref: string;
  printLabel: string;
  canPrint?: boolean;
}) {
  const t = useTranslations("Documents");
  const router = useRouter();

  const goBack = () => {
    if (window.history.length > 1) router.back();
    else router.push(fallbackHref);
  };

  return (
    <div className="space-y-2 print:hidden">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <Button variant="ghost" size="sm" className="-ms-2" onClick={goBack}>
          <ArrowLeft className="rtl:rotate-180" aria-hidden /> {backLabel}
        </Button>
        <Button onClick={() => window.print()} disabled={!canPrint}>
          <Printer aria-hidden /> {printLabel}
        </Button>
      </div>
      <p className="text-end text-xs text-muted-foreground">{t("pdfHint")}</p>
    </div>
  );
}
