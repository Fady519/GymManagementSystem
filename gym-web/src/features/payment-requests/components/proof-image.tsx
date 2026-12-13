"use client";

import { ExternalLink, ImageOff, RefreshCw } from "lucide-react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { useProofUrl } from "@/features/payment-requests/use-proof-url";
import { apiErrorMessage } from "@/lib/api-error";
import { cn } from "@/lib/utils";

/**
 * A private payment screenshot (fetched with the token, shown via a blob: URL). Clicking it opens
 * the full-size image in a new tab, through the same blob: URL (the CSP allows blob: images).
 */
export function ProofImage({
  requestId,
  fetchProof,
  alt,
  className,
}: {
  requestId: number;
  fetchProof: (id: number) => Promise<Blob>;
  alt: string;
  className?: string;
}) {
  const t = useTranslations("PaymentRequests.proof");
  const proof = useProofUrl(requestId, true, fetchProof);

  if (proof.loading) return <Skeleton className={cn("h-56 w-full rounded-lg", className)} />;

  if (!proof.url) {
    return (
      <div
        className={cn(
          "flex flex-col items-center gap-2 rounded-lg border border-dashed p-6 text-center text-sm text-muted-foreground",
          className,
        )}
      >
        <ImageOff className="size-6" aria-hidden />
        <p>{proof.error ? apiErrorMessage(proof.error) : t("loadError")}</p>
        <Button type="button" variant="outline" size="sm" onClick={proof.retry}>
          <RefreshCw /> {t("retry")}
        </Button>
      </div>
    );
  }

  return (
    <div className={cn("space-y-2", className)}>
      <a
        href={proof.url}
        target="_blank"
        rel="noopener noreferrer"
        className="block overflow-hidden rounded-lg border bg-muted/40"
        title={t("openFull")}
      >
        {/* A blob: URL from the api client, so next/image (which needs a real URL) can't be used. */}
        {/* eslint-disable-next-line @next/next/no-img-element */}
        <img src={proof.url} alt={alt} className="mx-auto max-h-96 w-auto object-contain" />
      </a>
      <Button variant="link" size="sm" className="h-auto p-0" asChild>
        <a href={proof.url} target="_blank" rel="noopener noreferrer">
          <ExternalLink /> {t("openFull")}
        </a>
      </Button>
    </div>
  );
}
