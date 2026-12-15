"use client";

import { useState } from "react";
import { MapPin } from "lucide-react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { isGoogleMapsEmbed } from "@/features/public-site/map-embed";

/**
 * The gym's Google Map, privacy-friendly: nothing is loaded from Google until the visitor clicks
 * "Show map" (no cookies or requests to Google before that). The link is checked again here, so
 * only a Google Maps embed can ever end up in the <iframe>; anything else renders nothing.
 */
export function GymMap({ embedUrl, gymName }: { embedUrl: string; gymName: string }) {
  const t = useTranslations("Home.contact.map");
  const [shown, setShown] = useState(false);

  if (!isGoogleMapsEmbed(embedUrl)) return null;

  return (
    <div className="relative aspect-[4/3] w-full overflow-hidden rounded-2xl border bg-card sm:aspect-[21/9]">
      {shown ? (
        <iframe
          src={embedUrl.trim()}
          title={t("title", { gym: gymName })}
          loading="lazy"
          // Locked down: no referrer sent to Google, and the frame only gets what the map needs (its
          // scripts, its own cookies, "Open in Google Maps" pop-ups) plus fullscreen.
          referrerPolicy="no-referrer"
          sandbox="allow-scripts allow-same-origin allow-popups allow-popups-to-escape-sandbox"
          // allow="fullscreen" only: with allowFullScreen as well the browser logs a console warning.
          allow="fullscreen"
          className="absolute inset-0 size-full border-0"
        />
      ) : (
        <div className="absolute inset-0 flex flex-col items-center justify-center gap-4 bg-muted/40 p-6 text-center">
          <span className="flex size-12 items-center justify-center rounded-2xl bg-primary/10 text-primary">
            <MapPin className="size-6" />
          </span>
          <div className="max-w-sm space-y-1">
            <p className="font-semibold">{t("heading")}</p>
            <p className="text-sm text-muted-foreground">{t("note")}</p>
          </div>
          <Button type="button" onClick={() => setShown(true)}>
            <MapPin /> {t("show")}
          </Button>
        </div>
      )}
    </div>
  );
}
