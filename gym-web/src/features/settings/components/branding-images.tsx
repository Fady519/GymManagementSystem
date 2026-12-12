"use client";

import { useId, useState } from "react";
import { GalleryHorizontalEnd, ImageUp, Loader2, Trash2, Upload, X } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import {
  AlertDialog,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { SettingsCard } from "@/features/settings/components/settings-ui";
import { useDeleteBrandingImage, useUploadBrandingImage } from "@/features/settings/queries";
import {
  BRANDING_IMAGE_TYPES,
  brandingImageProblem,
  type BrandingImageKind,
} from "@/features/settings/schemas";
import { useFormat } from "@/hooks/use-format";
import { DEFAULT_HERO_IMAGE, DEFAULT_LOGO } from "@/lib/branding";
import { toastError } from "@/lib/notify";
import { cn } from "@/lib/utils";
import type { GymSettingsResponse } from "@/types";

/** The built-in images the website uses while nothing is uploaded. */
const DEFAULT_BRANDING_IMAGES: Record<BrandingImageKind, string> = {
  logo: DEFAULT_LOGO,
  hero: DEFAULT_HERO_IMAGE,
};

/** The picked file plus a preview the <img> can show right away (a data: URL). */
type PickedImage = { file: File; preview: string };

/** The logo and hero image cards of the identity tab. Each uploads on its own, outside the form. */
export function BrandingImages({ settings }: { settings: GymSettingsResponse }) {
  return (
    <div className="grid gap-6 lg:grid-cols-2">
      <BrandingImageCard kind="logo" url={settings.logoUrl} />
      <BrandingImageCard kind="hero" url={settings.heroImageUrl} />
    </div>
  );
}

/**
 * One uploadable website image: shows the current one (or the built-in default), lets the admin
 * pick a file (click or drag & drop), checks it, previews it and uploads it with one click.
 * Remove goes back to the built-in image. Every change refreshes the public website.
 */
function BrandingImageCard({ kind, url }: { kind: BrandingImageKind; url: string | null }) {
  const t = useTranslations("GymSettings.images");
  const tSettings = useTranslations("GymSettings");
  const tCommon = useTranslations("Common");
  const f = useFormat();
  const inputId = useId();
  const upload = useUploadBrandingImage(kind);
  const remove = useDeleteBrandingImage(kind);

  const [picked, setPicked] = useState<PickedImage | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [dragging, setDragging] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);

  const pick = (file: File | undefined) => {
    if (!file) return;
    const problem = brandingImageProblem(file);
    if (problem) {
      setError(t(problem));
      return;
    }
    setError(null);
    const reader = new FileReader();
    reader.onload = () => setPicked({ file, preview: String(reader.result) });
    reader.onerror = () => setError(t("fileRead"));
    reader.readAsDataURL(file);
  };

  const onUpload = async () => {
    if (!picked) return;
    try {
      const { live } = await upload.mutateAsync(picked.file);
      setPicked(null);
      toast.success(t(`${kind}.uploaded`), {
        description: live ? tSettings("savedLive") : tSettings("savedSoon"),
      });
    } catch (err) {
      toastError(t("uploadError"), err);
    }
  };

  const onRemove = async () => {
    try {
      const { live } = await remove.mutateAsync();
      toast.success(t(`${kind}.removed`), {
        description: live ? tSettings("savedLive") : tSettings("savedSoon"),
      });
    } catch (err) {
      toastError(t("removeError"), err);
    } finally {
      setConfirmOpen(false);
    }
  };

  const size = (bytes: number) =>
    bytes < 1024 * 1024
      ? t("sizeKb", { value: f.number(Math.round(bytes / 1024)) })
      : t("sizeMb", { value: f.number(Math.round((bytes / 1024 / 1024) * 10) / 10) });

  const busy = upload.isPending || remove.isPending;
  const shown = picked?.preview ?? url ?? DEFAULT_BRANDING_IMAGES[kind];

  return (
    <SettingsCard
      icon={kind === "logo" ? <ImageUp /> : <GalleryHorizontalEnd />}
      title={t(`${kind}.title`)}
      description={t(`${kind}.hint`)}
    >
      <div
        onDragOver={(event) => {
          event.preventDefault();
          setDragging(true);
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={(event) => {
          event.preventDefault();
          setDragging(false);
          pick(event.dataTransfer.files[0]);
        }}
        className={cn(
          "flex flex-col items-center gap-4 rounded-xl border-2 border-dashed p-4 text-center transition-colors sm:flex-row sm:text-start",
          dragging ? "border-primary bg-primary/5" : "border-border",
          error && "border-destructive/60",
        )}
      >
        <div className="flex shrink-0 flex-col items-center gap-2">
          {/* eslint-disable-next-line @next/next/no-img-element -- a data: preview or an /uploads file: nothing for next/image to optimize */}
          <img
            src={shown}
            alt={picked ? t("previewAlt") : t(`${kind}.currentAlt`)}
            className={cn(
              "border bg-white shadow-sm",
              kind === "logo"
                ? "size-24 rounded-lg object-contain p-1"
                : "aspect-[2/3] w-24 rounded-lg object-cover",
            )}
          />
          {!picked && !url && <Badge variant="secondary">{t("default")}</Badge>}
        </div>

        <div className="grid min-w-0 flex-1 gap-3">
          <div className="grid gap-1">
            {picked ? (
              <>
                <p className="font-medium break-all">{picked.file.name}</p>
                <p className="text-sm text-muted-foreground">
                  {size(picked.file.size)} · {t("previewNote")}
                </p>
              </>
            ) : (
              <>
                <p className="text-sm text-muted-foreground">{t("rules")}</p>
                <p className="text-xs text-muted-foreground">{t(`${kind}.recommended`)}</p>
              </>
            )}
          </div>

          <div className="flex flex-wrap justify-center gap-2 sm:justify-start">
            {picked ? (
              <>
                <Button type="button" onClick={onUpload} disabled={busy}>
                  {upload.isPending ? <Loader2 className="animate-spin" /> : <Upload />}
                  {upload.isPending ? t("uploading") : t("upload")}
                </Button>
                <Button
                  type="button"
                  variant="ghost"
                  onClick={() => setPicked(null)}
                  disabled={busy}
                >
                  <X /> {tCommon("cancel")}
                </Button>
              </>
            ) : (
              <>
                {/* A <label> styled as a button opens the file input (still keyboard-focusable). */}
                <Button variant="outline" asChild>
                  <label htmlFor={inputId} className="cursor-pointer">
                    <ImageUp /> {url ? t("change") : t("choose")}
                  </label>
                </Button>
                {url && (
                  <Button
                    type="button"
                    variant="ghost"
                    className="text-destructive hover:text-destructive"
                    onClick={() => setConfirmOpen(true)}
                    disabled={busy}
                  >
                    <Trash2 /> {t("remove")}
                  </Button>
                )}
              </>
            )}
          </div>
        </div>

        <input
          id={inputId}
          type="file"
          accept={BRANDING_IMAGE_TYPES.join(",")}
          className="sr-only"
          onChange={(event) => {
            pick(event.target.files?.[0]);
            // Reset so picking the same file again still fires onChange.
            event.target.value = "";
          }}
        />
      </div>
      {error && (
        <p role="alert" className="text-sm text-destructive">
          {error}
        </p>
      )}

      <AlertDialog
        open={confirmOpen}
        onOpenChange={(open) => !remove.isPending && setConfirmOpen(open)}
      >
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t(`${kind}.removeTitle`)}</AlertDialogTitle>
            <AlertDialogDescription>{t("removeBody")}</AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel disabled={remove.isPending}>{tCommon("cancel")}</AlertDialogCancel>
            {/* A plain Button (not AlertDialogAction) so the dialog stays open until the request ends. */}
            <Button variant="destructive" onClick={onRemove} disabled={remove.isPending}>
              {remove.isPending && <Loader2 className="animate-spin" />}
              {t("removeConfirm")}
            </Button>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </SettingsCard>
  );
}
