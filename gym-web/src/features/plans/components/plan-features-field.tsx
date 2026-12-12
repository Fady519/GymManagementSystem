"use client";

import { useFieldArray, type Control, type FieldErrors, type UseFormRegister } from "react-hook-form";
import { ArrowDown, ArrowUp, ListChecks, Plus, X } from "lucide-react";
import { useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { fieldProps } from "@/components/shared/form-field";
import {
  PLAN_FEATURE_MAX,
  PLAN_FEATURES_MAX,
  type PlanValues,
} from "@/features/plans/schemas";
import { useFormat } from "@/hooks/use-format";

/**
 * "What's included" lines of a plan: up to 8 rows, each with an English and an Arabic text,
 * that can be added, removed and moved up or down. Lines empty in both languages are dropped on save.
 */
export function PlanFeaturesField({
  control,
  register,
  errors,
}: {
  control: Control<PlanValues>;
  register: UseFormRegister<PlanValues>;
  errors: FieldErrors<PlanValues>["features"];
}) {
  const t = useTranslations("Plans.form.features");
  const f = useFormat();
  const { fields, append, remove, move } = useFieldArray({ control, name: "features" });
  const full = fields.length >= PLAN_FEATURES_MAX;
  const listError = errors?.root?.message ?? errors?.message;

  return (
    <fieldset className="grid gap-3">
      <legend className="mb-3 flex w-full flex-wrap items-center justify-between gap-2">
        <span className="flex items-center gap-2 text-sm font-medium">
          <ListChecks className="size-4 text-primary" aria-hidden />
          {t("title")}
        </span>
        <span className="text-xs text-muted-foreground tabular-nums">
          {t("count", { count: f.number(fields.length), max: f.number(PLAN_FEATURES_MAX) })}
        </span>
      </legend>
      <p className="-mt-1 text-sm text-muted-foreground">{t("hint")}</p>

      {fields.length > 0 && (
        <ol className="grid gap-3">
          {fields.map((field, i) => {
            const number = f.number(i + 1);
            const rowErrors = errors?.[i];
            const enId = `plan-feature-${field.id}-en`;
            const arId = `plan-feature-${field.id}-ar`;
            return (
              <li key={field.id} className="grid gap-2 rounded-lg border p-3">
                <div className="flex items-center justify-between gap-2">
                  <span className="text-xs font-medium text-muted-foreground">
                    {t("row", { number })}
                  </span>
                  <div className="flex items-center gap-0.5">
                    <Button
                      type="button"
                      variant="ghost"
                      size="icon"
                      className="size-7"
                      disabled={i === 0}
                      onClick={() => move(i, i - 1)}
                      aria-label={t("moveUp", { number })}
                      title={t("moveUp", { number })}
                    >
                      <ArrowUp />
                    </Button>
                    <Button
                      type="button"
                      variant="ghost"
                      size="icon"
                      className="size-7"
                      disabled={i === fields.length - 1}
                      onClick={() => move(i, i + 1)}
                      aria-label={t("moveDown", { number })}
                      title={t("moveDown", { number })}
                    >
                      <ArrowDown />
                    </Button>
                    <Button
                      type="button"
                      variant="ghost"
                      size="icon"
                      className="size-7 text-muted-foreground hover:text-destructive"
                      onClick={() => remove(i)}
                      aria-label={t("remove", { number })}
                      title={t("remove", { number })}
                    >
                      <X />
                    </Button>
                  </div>
                </div>
                <div className="grid gap-2 sm:grid-cols-2">
                  <div className="grid gap-1">
                    <label htmlFor={enId} className="sr-only">
                      {t("english", { number })}
                    </label>
                    <Input
                      {...fieldProps(enId, rowErrors?.textEn?.message)}
                      dir="ltr"
                      lang="en"
                      maxLength={PLAN_FEATURE_MAX}
                      placeholder={t("englishPlaceholder")}
                      {...register(`features.${i}.textEn`)}
                    />
                    {rowErrors?.textEn?.message && (
                      <p id={`${enId}-error`} role="alert" className="text-sm text-destructive">
                        {rowErrors.textEn.message}
                      </p>
                    )}
                  </div>
                  <div className="grid gap-1">
                    <label htmlFor={arId} className="sr-only">
                      {t("arabic", { number })}
                    </label>
                    <Input
                      {...fieldProps(arId, rowErrors?.textAr?.message)}
                      dir="rtl"
                      lang="ar"
                      maxLength={PLAN_FEATURE_MAX}
                      placeholder={t("arabicPlaceholder")}
                      {...register(`features.${i}.textAr`)}
                    />
                    {rowErrors?.textAr?.message && (
                      <p id={`${arId}-error`} role="alert" className="text-sm text-destructive">
                        {rowErrors.textAr.message}
                      </p>
                    )}
                  </div>
                </div>
              </li>
            );
          })}
        </ol>
      )}

      {listError && (
        <p role="alert" className="text-sm text-destructive">
          {listError}
        </p>
      )}

      <Button
        type="button"
        variant="outline"
        size="sm"
        className="justify-self-start"
        disabled={full}
        onClick={() =>
          append(
            { textEn: "", textAr: "" },
            { focusName: `features.${fields.length}.textEn` },
          )
        }
      >
        <Plus /> {full ? t("full") : t("add")}
      </Button>
    </fieldset>
  );
}
