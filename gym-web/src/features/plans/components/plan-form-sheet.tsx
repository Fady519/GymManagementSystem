"use client";

import { useMemo } from "react";
import { useForm, useWatch, type Path } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import { FormSheet } from "@/components/shared/form-sheet";
import { PlanFeaturesField } from "@/features/plans/components/plan-features-field";
import { useSavePlan } from "@/features/plans/queries";
import {
  PLAN_DAYS_MAX,
  PLAN_DESCRIPTION_MAX,
  PLAN_NAME_MAX,
  planSchema,
  toFeatureDtos,
  type PlanValues,
} from "@/features/plans/schemas";
import { useFormat } from "@/hooks/use-format";
import { applyServerErrors } from "@/lib/form-errors";
import { ApiError } from "@/lib/api-error";
import { monthlyPrice } from "@/lib/format";
import { isolate } from "@/lib/bidi";
import { useLocalized } from "@/lib/localized";
import type { PlanResponse } from "@/types";

const FORM_ID = "plan-form";
const FIELDS = [
  "name",
  "nameAr",
  "description",
  "descriptionAr",
  "durationDays",
  "price",
  "features",
] as const;

/**
 * The API names feature errors like "features[2].textAr" (or "Features[2].TextAr"): point each one at
 * its box. Note: the API drops lines empty in both languages, so the row numbers match the form only
 * when there are no empty rows in between (the form's own rules catch the same mistakes first anyway).
 */
function featureAliases(error: unknown): Partial<Record<string, Path<PlanValues>>> {
  const aliases: Partial<Record<string, Path<PlanValues>>> = {};
  if (!(error instanceof ApiError)) return aliases;
  for (const key of Object.keys(error.fieldErrors)) {
    const match = /^features\[(\d+)\]\.text(en|ar)$/i.exec(key);
    if (match) {
      aliases[key] =
        `features.${Number(match[1])}.text${match[2].toLowerCase() === "en" ? "En" : "Ar"}` as Path<PlanValues>;
    }
  }
  return aliases;
}

type PlanFormProps = {
  plan: PlanResponse | null;
  save: ReturnType<typeof useSavePlan>;
  onSaved: () => void;
};

function PlanForm({ plan, save, onSaved }: PlanFormProps) {
  const t = useTranslations("Plans.form");
  const tErrors = useTranslations("Plans.errors");
  const tValidation = useTranslations("Validation");
  const f = useFormat();
  const l = useLocalized();
  // The rules with messages in the current language.
  const schema = useMemo(
    () => planSchema(tErrors, tValidation, f.money),
    [tErrors, tValidation, f.money],
  );
  const {
    register,
    handleSubmit,
    setError,
    control,
    formState: { errors },
  } = useForm<PlanValues>({
    resolver: zodResolver(schema),
    defaultValues: plan
      ? {
          name: plan.name,
          nameAr: plan.nameAr ?? "",
          description: plan.description,
          descriptionAr: plan.descriptionAr ?? "",
          durationDays: String(plan.durationDays),
          price: String(plan.price),
          features: plan.features.map((feature) => ({
            textEn: feature.textEn ?? "",
            textAr: feature.textAr ?? "",
          })),
        }
      : {
          name: "",
          nameAr: "",
          description: "",
          descriptionAr: "",
          durationDays: "30",
          price: "",
          features: [],
        },
  });

  // Live preview of the monthly price, the number members compare plans by.
  const [days, price] = useWatch({ control, name: ["durationDays", "price"] });
  const daysNumber = Number(days);
  const priceNumber = Number(price);
  const validDays = daysNumber >= 1 && daysNumber <= PLAN_DAYS_MAX;
  const canPreview = validDays && priceNumber > 0;

  const onSubmit = async (values: PlanValues) => {
    try {
      const saved = await save.mutateAsync({
        id: plan?.id ?? null,
        body: {
          name: values.name,
          nameAr: values.nameAr || null,
          description: values.description,
          descriptionAr: values.descriptionAr || null,
          durationDays: Number(values.durationDays),
          price: Number(values.price),
          features: toFeatureDtos(values.features),
        },
      });
      toast.success(plan ? t("updated") : t("created"), {
        description: plan
          ? t("updatedDescription", {
              name: isolate(l(saved.name, saved.nameAr)),
              price: f.money(saved.price),
            })
          : t("createdDescription", { name: isolate(l(saved.name, saved.nameAr)) }),
      });
      onSaved();
    } catch (error) {
      applyServerErrors(error, setError, FIELDS, {
        codes: { "Plan.NameTaken": "name" },
        aliases: featureAliases(error),
      });
    }
  };

  return (
    <form id={FORM_ID} onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-5">
      <FormError message={errors.root?.server?.message} />

      <div className="grid gap-5 sm:grid-cols-2">
        <FormField id="plan-name" label={t("name")} error={errors.name?.message}>
          <Input
            {...fieldProps("plan-name", errors.name?.message)}
            placeholder={t("namePlaceholder")}
            maxLength={PLAN_NAME_MAX}
            autoFocus
            dir="ltr"
            lang="en"
            {...register("name")}
          />
        </FormField>

        <FormField
          id="plan-name-ar"
          label={t("nameAr")}
          error={errors.nameAr?.message}
          description={t("nameArHint")}
        >
          <Input
            {...fieldProps("plan-name-ar", errors.nameAr?.message, true)}
            placeholder={t("nameArPlaceholder")}
            maxLength={PLAN_NAME_MAX}
            dir="rtl"
            lang="ar"
            {...register("nameAr")}
          />
        </FormField>
      </div>

      <FormField
        id="plan-description"
        label={t("description")}
        error={errors.description?.message}
        description={t("descriptionHint")}
      >
        <Textarea
          {...fieldProps("plan-description", errors.description?.message, true)}
          placeholder={t("descriptionPlaceholder")}
          maxLength={PLAN_DESCRIPTION_MAX}
          rows={3}
          dir="ltr"
          lang="en"
          {...register("description")}
        />
      </FormField>

      <FormField
        id="plan-description-ar"
        label={t("descriptionAr")}
        error={errors.descriptionAr?.message}
        description={t("descriptionArHint")}
      >
        <Textarea
          {...fieldProps("plan-description-ar", errors.descriptionAr?.message, true)}
          placeholder={t("descriptionArPlaceholder")}
          maxLength={PLAN_DESCRIPTION_MAX}
          rows={3}
          dir="rtl"
          lang="ar"
          {...register("descriptionAr")}
        />
      </FormField>

      <div className="grid gap-5 sm:grid-cols-2">
        <FormField
          id="plan-duration"
          label={t("duration")}
          error={errors.durationDays?.message}
          description={
            validDays ? f.duration(daysNumber) : t("durationRange", { max: PLAN_DAYS_MAX })
          }
        >
          <Input
            {...fieldProps("plan-duration", errors.durationDays?.message, true)}
            inputMode="numeric"
            dir="ltr"
            maxLength={3}
            {...register("durationDays")}
          />
        </FormField>

        <FormField
          id="plan-price"
          label={t("price")}
          error={errors.price?.message}
          description={
            canPreview
              ? t("perMonthPreview", { price: f.money(monthlyPrice(priceNumber, daysNumber)) })
              : t("priceHint")
          }
        >
          <Input
            {...fieldProps("plan-price", errors.price?.message, true)}
            inputMode="decimal"
            dir="ltr"
            placeholder="1500"
            maxLength={9}
            {...register("price")}
          />
        </FormField>
      </div>

      <div className="border-t pt-5">
        <PlanFeaturesField control={control} register={register} errors={errors.features} />
      </div>
    </form>
  );
}

type PlanFormSheetProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** The plan to edit, or null to create a new one. */
  plan: PlanResponse | null;
};

/** The side panel for adding or editing a plan. */
export function PlanFormSheet({ open, onOpenChange, plan }: PlanFormSheetProps) {
  const t = useTranslations("Plans.form");
  const tCommon = useTranslations("Common");
  const save = useSavePlan();
  const l = useLocalized();

  return (
    <FormSheet
      open={open}
      onOpenChange={onOpenChange}
      title={plan ? t("titleEdit", { name: isolate(l(plan.name, plan.nameAr)) }) : t("titleNew")}
      description={plan ? t("descriptionEdit") : t("descriptionNew")}
      formId={FORM_ID}
      submitLabel={plan ? tCommon("save") : t("submitNew")}
      submitting={save.isPending}
    >
      {/* The sheet unmounts its content when closed, so the form starts fresh every time it opens. */}
      <PlanForm plan={plan} save={save} onSaved={() => onOpenChange(false)} />
    </FormSheet>
  );
}
