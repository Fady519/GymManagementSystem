"use client";

import { useMemo } from "react";
import { useForm, useWatch, type Control, type UseFormRegister } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { Link2, MapPin, Palette, Store, TriangleAlert } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import {
  SaveBar,
  SettingsCard,
  useReportDirty,
  type SectionFormProps,
} from "@/features/settings/components/settings-ui";
import { useUpdateGymSettings } from "@/features/settings/queries";
import {
  ADDRESS_MAX,
  GYM_NAME_MAX,
  IDENTITY_FIELDS,
  identitySchema,
  MAP_URL_MAX,
  SOCIAL_URL_MAX,
  toGymRequest,
  toIdentityValues,
  type IdentityValues,
} from "@/features/settings/schemas";
import { extractEmbedSrc, MAP_EMBED_URL_MAX } from "@/features/public-site/map-embed";
import { contrast, isHexColor } from "@/lib/brand-color";
import { applyServerErrors } from "@/lib/form-errors";
import type { GymSettingsResponse } from "@/types";

const WHITE = "#ffffff";
const INK = "#111827";
/** What the colour picker shows while no brand colour is set (the box itself stays empty). */
const PICKER_FALLBACK = "#1e1eb4";

/** Identity, contact, location, social links and the optional brand colour (PUT /api/settings/gym). */
export function IdentityForm({
  settings,
  onDirtyChange,
}: { settings: GymSettingsResponse } & SectionFormProps) {
  const t = useTranslations("GymSettings");
  const tErrors = useTranslations("GymSettings.errors");
  const save = useUpdateGymSettings();
  const schema = useMemo(() => identitySchema(tErrors), [tErrors]);

  const {
    register,
    handleSubmit,
    setError,
    setValue,
    reset,
    control,
    formState: { errors, isDirty },
  } = useForm<IdentityValues>({
    resolver: zodResolver(schema),
    defaultValues: toIdentityValues(settings),
  });
  useReportDirty(isDirty, onDirtyChange);

  const onSubmit = async (values: IdentityValues) => {
    try {
      // The website texts are saved by the same endpoint: send them back as they are now.
      const { saved, live } = await save.mutateAsync(toGymRequest(settings, values));
      reset(toIdentityValues(saved));
      toast.success(t("savedIdentity"), { description: live ? t("savedLive") : t("savedSoon") });
    } catch (error) {
      applyServerErrors(error, setError, IDENTITY_FIELDS);
    }
  };

  /** Label + input for a text field, with its error and help text wired up. */
  const text = (
    name: Exclude<(typeof IDENTITY_FIELDS)[number], "brandColor" | "mapEmbedUrl">,
    options: {
      maxLength?: number;
      type?: string;
      dir?: "ltr" | "rtl" | "auto";
      hint?: string;
      placeholder?: string;
    } = {},
  ) => {
    const id = `gym-${name}`;
    const error = errors[name]?.message;
    return (
      <FormField
        id={id} // Every text field has its label under GymSettings.fields.<name>.
        label={t(`fields.${name}`)}
        error={error}
        description={options.hint}
      >
        <Input
          {...fieldProps(id, error, Boolean(options.hint))}
          type={options.type ?? "text"}
          dir={options.dir}
          maxLength={options.maxLength}
          placeholder={options.placeholder}
          {...register(name)}
        />
      </FormField>
    );
  };

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-6">
      <FormError message={errors.root?.server?.message} />

      <div className="grid gap-6 lg:grid-cols-2">
        <SettingsCard icon={<Store />} title={t("details")} description={t("detailsHint")}>
          {text("gymName", { maxLength: GYM_NAME_MAX, dir: "auto" })}
          <div className="grid gap-5 sm:grid-cols-2">
            {text("phone", {
              type: "tel",
              dir: "ltr",
              maxLength: 20,
              placeholder: "+20 100 555 0199",
            })}
            {text("whatsApp", {
              type: "tel",
              dir: "ltr",
              maxLength: 20,
              hint: t("fields.whatsAppHint"),
            })}
          </div>
          {text("email", { type: "email", dir: "ltr", maxLength: 100 })}
        </SettingsCard>

        <SettingsCard icon={<MapPin />} title={t("location")} description={t("locationHint")}>
          {/* One address in any language: dir="auto" follows the text the admin types. */}
          {text("address", { dir: "auto", maxLength: ADDRESS_MAX })}
          {text("mapUrl", {
            type: "url",
            dir: "ltr",
            maxLength: MAP_URL_MAX,
            hint: t("fields.mapUrlHint"),
          })}
          <FormField
            id="gym-mapEmbedUrl"
            label={t("fields.mapEmbedUrl")}
            error={errors.mapEmbedUrl?.message}
            description={t("fields.mapEmbedUrlHint")}
          >
            <Input
              {...fieldProps("gym-mapEmbedUrl", errors.mapEmbedUrl?.message, true)}
              type="url"
              dir="ltr"
              maxLength={MAP_EMBED_URL_MAX}
              placeholder="https://www.google.com/maps/embed?pb=…"
              spellCheck={false}
              autoComplete="off"
              {...register("mapEmbedUrl")}
              // Google's dialog copies a whole <iframe> snippet: keep only the link inside src.
              onPaste={(event) => {
                const pasted = event.clipboardData.getData("text");
                const src = extractEmbedSrc(pasted);
                if (src === pasted.trim()) return;
                event.preventDefault();
                setValue("mapEmbedUrl", src, { shouldDirty: true, shouldValidate: true });
              }}
            />
          </FormField>
        </SettingsCard>

        <SettingsCard icon={<Link2 />} title={t("social")} description={t("socialHint")}>
          {text("facebookUrl", {
            type: "url",
            dir: "ltr",
            maxLength: SOCIAL_URL_MAX,
            placeholder: "https://facebook.com/…",
          })}
          {text("instagramUrl", {
            type: "url",
            dir: "ltr",
            maxLength: SOCIAL_URL_MAX,
            placeholder: "https://instagram.com/…",
          })}
        </SettingsCard>

        <SettingsCard icon={<Palette />} title={t("brand.title")} description={t("brand.hint")}>
          <BrandColorField
            control={control}
            register={register}
            error={errors.brandColor?.message}
            onPick={(color) =>
              setValue("brandColor", color, { shouldDirty: true, shouldValidate: true })
            }
          />
        </SettingsCard>
      </div>

      <SaveBar dirty={isDirty} pending={save.isPending} onDiscard={() => reset()} />
    </form>
  );
}

/**
 * The brand colour: a colour picker and a hex box kept in sync, a live preview with the text colour
 * the app will use on it (white or near-black, whichever reads better, like lib/brand-color.ts),
 * and a note when white text would be hard to read.
 */
function BrandColorField({
  control,
  register,
  error,
  onPick,
}: {
  control: Control<IdentityValues>;
  register: UseFormRegister<IdentityValues>;
  error: string | undefined;
  onPick: (color: string) => void;
}) {
  const t = useTranslations("GymSettings.brand");
  const value = useWatch({ control, name: "brandColor" }).trim();
  const color = isHexColor(value) ? value : null;
  const onWhite = color ? contrast(color, WHITE) : 0;
  const textColor = color && onWhite >= contrast(color, INK) ? WHITE : INK;
  const lowContrast = color !== null && onWhite < 4.5;

  return (
    <div className="grid gap-5">
      <div className="flex flex-wrap items-end gap-3">
        <div className="grid gap-2">
          <label htmlFor="gym-brandPicker" className="text-sm font-medium">
            {t("picker")}
          </label>
          <input
            id="gym-brandPicker"
            type="color"
            value={(color ?? PICKER_FALLBACK).toLowerCase()}
            onChange={(e) => onPick(e.target.value.toUpperCase())}
            className="h-9 w-14 cursor-pointer rounded-md border bg-background p-1"
          />
        </div>
        <FormField id="gym-brandColor" label={t("hex")} error={error} className="min-w-40 flex-1">
          <Input
            {...fieldProps("gym-brandColor", error)}
            dir="ltr"
            maxLength={7}
            placeholder="#1E1EB4"
            spellCheck={false}
            autoComplete="off"
            className="font-mono uppercase"
            {...register("brandColor")}
          />
        </FormField>
        <Button type="button" variant="outline" disabled={!value} onClick={() => onPick("")}>
          {t("useDefault")}
        </Button>
      </div>

      <div className="grid gap-3 rounded-xl border bg-muted/40 p-4">
        <p className="text-sm font-medium">{t("preview")}</p>
        {color ? (
          <div className="flex flex-wrap items-center gap-3">
            {/* Inline colours on purpose: this previews a colour that isn't saved yet. */}
            <span
              className="inline-flex h-9 items-center rounded-md px-4 text-sm font-medium shadow-sm"
              style={{ backgroundColor: color, color: textColor }}
            >
              {t("sampleButton")}
            </span>
            <span
              className="inline-flex h-6 items-center rounded-full px-2.5 text-xs font-medium"
              style={{ backgroundColor: color, color: textColor }}
            >
              {t("sampleBadge")}
            </span>
          </div>
        ) : (
          <p className="text-sm text-muted-foreground">{t("empty")}</p>
        )}
        {lowContrast && (
          <p className="flex items-start gap-2 rounded-lg border border-warning/30 bg-warning/10 p-3 text-sm">
            <TriangleAlert className="mt-0.5 size-4 shrink-0 text-warning" aria-hidden />
            {t("lowContrast")}
          </p>
        )}
      </div>
    </div>
  );
}
