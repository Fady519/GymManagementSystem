"use client";

import { useState } from "react";
import { Check, Copy } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";

/**
 * A small "Copy" button for a payment detail (InstaPay address, wallet number, amount...).
 * `label` says what is copied, for screen readers and the toast ("InstaPay address copied").
 */
export function CopyButton({
  value,
  label,
  className,
}: {
  value: string;
  label: string;
  className?: string;
}) {
  const t = useTranslations("PayForPlan.copy");
  const [copied, setCopied] = useState(false);

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(value);
      setCopied(true);
      toast.success(t("copied", { what: label }));
      setTimeout(() => setCopied(false), 2000);
    } catch {
      toast.error(t("failed"));
    }
  };

  return (
    <Button
      type="button"
      variant="outline"
      size="sm"
      onClick={copy}
      aria-label={t("copyWhat", { what: label })}
      className={cn("shrink-0", className)}
    >
      {copied ? <Check className="text-success" /> : <Copy />}
      {copied ? t("done") : t("copy")}
    </Button>
  );
}
