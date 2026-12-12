"use client";

import { useMemo } from "react";
import { useForm, useWatch, type Control, type UseFormRegister } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { Megaphone } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import {
  SaveBar,
  SettingsCard,
  useReportDirty,
  type SectionFormProps,
} from "@/features/settings/components/settings-ui";
import { useUpdateGymSettings } from "@/features/settings/queries";
import {
  toGymRequest,
  toWebsiteTextsValues,
  WEBSITE_TEXT_FIELDS,
  WEBSITE_TEXTS,
  websiteTextsSchema,
  type WebsiteText,
  type WebsiteTextsValues,
} from "@/features/settings/schemas";
import { useFormat } from "@/hooks/use-format";
import { applyServerErrors } from "@/lib/form-errors";
import type { GymSettingsResponse } from "@/types";

const TEXTS = Object.keys(WEBSITE_TEXTS) as WebsiteText[];
/** Longer texts get a multi-line box. */
const ROWS: Partial<Record<WebsiteText, number>> = { heroSubtitle: 3, about: 6 };

/** The bilingual texts of the public website (PUT /api/settings/gym, all optional). */
export function WebsiteTextsForm({
  settings,
  onDirtyChange,
}: { settings: GymSettingsResponse } & SectionFormProps) {
  const t = useTranslations("GymSettings");
  const tErrors = useTranslations("GymSettings.errors");
  const save = useUpdateGymSettings();
  const schema = useMemo(() => websiteTextsSchema(tErrors), [tErrors]);

  const {
    register,
    handleSubmit,
    setError,
    reset,
    control,
    formState: { errors, isDirty },
  } = useForm<WebsiteTextsValues>({
    resolver: zodResolver(schema),
    defaultValues: toWebsiteTextsValues(settings),
  });
  useReportDirty(isDirty, onDirtyChange);

  const onSubmit = async (values: WebsiteTextsValues) => {
    try {
      // Identity and contact are saved by the same endpoint: send them back as they are now.
      const { saved, live } = await save.mutateAsync(toGymRequest(settings, values));
      reset(toWebsiteTextsValues(saved));
      toast.success(t("savedTexts"), { description: live ? t("savedLive") : t("savedSoon") });
    } catch (error) {
      applyServerErrors(error, setError, WEBSITE_TEXT_FIELDS);
    }
  };

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-6">
      <FormError message={errors.root?.server?.message} />

      <SettingsCard icon={<Megaphone />} title={t("texts.title")} description={t("texts.hint")}>
        {TEXTS.map((text) => (
          <fieldset key={text} className="grid gap-4 border-t pt-5 first:border-t-0 first:pt-0">
            <legend className="sr-only">{t(`texts.${text}.label`)}</legend>
            <div aria-hidden className="space-y-1">
              <p className="text-sm font-medium">{t(`texts.${text}.label`)}</p>
              <p className="text-sm text-muted-foreground">{t(`texts.${text}.hint`)}</p>
            </div>
            <div className="grid gap-4 md:grid-cols-2">
              <TextBox
                name={`${text}En`}
                label={t("texts.english")}
                groupLabel={t(`texts.${text}.label`)}
                dir="ltr"
                lang="en"
                max={WEBSITE_TEXTS[text]}
                rows={ROWS[text]}
                control={control}
                error={errors[`${text}En`]?.message}
                register={register}
              />
              <TextBox
                name={`${text}Ar`}
                label={t("texts.arabic")}
                groupLabel={t(`texts.${text}.label`)}
                dir="rtl"
                lang="ar"
                max={WEBSITE_TEXTS[text]}
                rows={ROWS[text]}
                control={control}
                error={errors[`${text}Ar`]?.message}
                register={register}
              />
            </div>
          </fieldset>
        ))}
      </SettingsCard>

      <SaveBar dirty={isDirty} pending={save.isPending} onDiscard={() => reset()} />
    </form>
  );
}

/** One language of one text, with a live "12 / 120" counter. */
function TextBox({
  name,
  label,
  groupLabel,
  dir,
  lang,
  max,
  rows,
  control,
  error,
  register,
}: {
  name: (typeof WEBSITE_TEXT_FIELDS)[number];
  label: string;
  groupLabel: string;
  dir: "ltr" | "rtl";
  lang: "en" | "ar";
  max: number;
  rows?: number;
  control: Control<WebsiteTextsValues>;
  error: string | undefined;
  register: UseFormRegister<WebsiteTextsValues>;
}) {
  const t = useTranslations("GymSettings.texts");
  const f = useFormat();
  const length = useWatch({ control, name }).length;
  const id = `gym-${name}`;
  const common = {
    ...fieldProps(id, error, true),
    // The screen reader hears "Tagline, English" rather than just "English".
    "aria-label": `${groupLabel} – ${label}`,
    dir,
    lang,
    maxLength: max,
    ...register(name),
  };

  return (
    <FormField
      id={id}
      label={label}
      error={error}
      description={t("count", { count: f.number(length), max: f.number(max) })}
    >
      {rows ? <Textarea rows={rows} {...common} /> : <Input {...common} />}
    </FormField>
  );
}
