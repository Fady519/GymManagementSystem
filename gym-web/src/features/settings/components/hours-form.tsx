"use client";

import { useMemo, useState } from "react";
import { Controller, useFieldArray, useForm, useWatch, type Path } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { CalendarClock, Clock, CopyCheck, Plus, Trash2 } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Switch } from "@/components/ui/switch";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import {
  SaveBar,
  SettingsCard,
  TimeField,
  useReportDirty,
  type SectionFormProps,
} from "@/features/settings/components/settings-ui";
import { useUpdateOpeningHours } from "@/features/settings/queries";
import {
  hoursFieldPath,
  hoursSchema,
  MAX_SPECIAL_HOURS,
  MAX_SPECIAL_RANGE_DAYS,
  SPECIAL_LABEL_MAX,
  toHoursRequest,
  toHoursValues,
  type HoursValues,
  type SpecialHoursRow,
} from "@/features/settings/schemas";
import { useFormat } from "@/hooks/use-format";
import { ApiError } from "@/lib/api-error";
import { useGymTime } from "@/hooks/use-gym-time";
import { applyServerErrors } from "@/lib/form-errors";
import type { DayOfWeek, GymSettingsResponse } from "@/types";

/** Weekly opening hours and special hours (PUT /api/settings/hours). */
export function HoursForm({
  settings,
  onDirtyChange,
}: { settings: GymSettingsResponse } & SectionFormProps) {
  const t = useTranslations("GymSettings");
  const tErrors = useTranslations("GymSettings.errors");
  const f = useFormat();
  const gt = useGymTime();
  const save = useUpdateOpeningHours();
  const schema = useMemo(() => hoursSchema(tErrors), [tErrors]);
  // Read once: which saved periods are already over (shown with an "Ended" badge).
  const [today] = useState(() => gt.today());

  const {
    register,
    handleSubmit,
    setError,
    setValue,
    getValues,
    reset,
    control,
    formState: { errors, isDirty, isSubmitted },
  } = useForm<HoursValues>({
    resolver: zodResolver(schema),
    defaultValues: toHoursValues(settings),
  });
  useReportDirty(isDirty, onDirtyChange);

  const special = useFieldArray({ control, name: "specialHours" });
  const week = useWatch({ control, name: "openingHours" });
  const periods = useWatch({ control, name: "specialHours" });

  const onSubmit = async (values: HoursValues) => {
    try {
      const { saved, live } = await save.mutateAsync(toHoursRequest(values));
      reset(toHoursValues(saved));
      toast.success(t("savedHours"), { description: live ? t("savedLive") : t("savedSoon") });
    } catch (error) {
      // The API names rows like "specialHours[2].endDate": point each message at its box.
      const aliases: Partial<Record<string, Path<HoursValues>>> = {};
      if (error instanceof ApiError) {
        for (const key of Object.keys(error.fieldErrors)) {
          const path = hoursFieldPath(key);
          if (path) aliases[key] = path as Path<HoursValues>;
        }
      }
      applyServerErrors(error, setError, [], { aliases });
    }
  };

  /** Gives every day the same hours as the chosen one. */
  const copyToAll = (from: number) => {
    const source = getValues(`openingHours.${from}`);
    const options = { shouldDirty: true, shouldValidate: isSubmitted };
    getValues("openingHours").forEach((_, i) => {
      if (i === from) return;
      setValue(`openingHours.${i}.closed`, source.closed, options);
      setValue(`openingHours.${i}.opensAt`, source.opensAt, options);
      setValue(`openingHours.${i}.closesAt`, source.closesAt, options);
    });
    toast.success(t("hoursCopied", { day: t(`days.${source.day as DayOfWeek}`) }));
  };

  const addPeriod = () => {
    const row: SpecialHoursRow = {
      startDate: today,
      endDate: today,
      labelEn: "",
      labelAr: "",
      closed: true,
      opensAt: "",
      closesAt: "",
    };
    special.append(row, { focusName: `specialHours.${special.fields.length}.startDate` });
  };

  const specialRootError =
    errors.specialHours?.root?.message ?? errors.specialHours?.message ?? undefined;

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-6">
      <FormError message={errors.root?.server?.message} />

      <SettingsCard icon={<Clock />} title={t("hours")} description={t("hoursHint")}>
        <ul className="divide-y">
          {week.map((row, i) => {
            const day = row.day as DayOfWeek;
            const dayName = t(`days.${day}`);
            const rowErrors = errors.openingHours?.[i];
            return (
              <li
                key={day}
                className="grid gap-3 py-3 first:pt-0 last:pb-0 sm:grid-cols-[7rem_9rem_1fr_auto] sm:items-start"
              >
                <span className="text-sm font-medium sm:pt-2">{dayName}</span>
                <div className="flex items-center gap-2 sm:pt-1.5">
                  <Controller
                    control={control}
                    name={`openingHours.${i}.closed`}
                    render={({ field }) => (
                      <Switch
                        id={`hours-${day}-open`}
                        checked={!field.value}
                        onCheckedChange={(open) => field.onChange(!open)}
                      />
                    )}
                  />
                  <Label
                    htmlFor={`hours-${day}-open`}
                    className="text-sm font-normal text-muted-foreground"
                  >
                    {row.closed ? t("fields.closed") : t("fields.open")}
                  </Label>
                </div>
                {row.closed ? (
                  <p className="text-sm text-muted-foreground sm:pt-2">{t("closedAllDay")}</p>
                ) : (
                  <div className="grid grid-cols-2 gap-3">
                    <TimeField
                      id={`hours-${day}-opens`}
                      label={t("fields.opensOn", { day: dayName })}
                      hideLabel
                      error={rowErrors?.opensAt?.message}
                      {...register(`openingHours.${i}.opensAt`)}
                    />
                    <TimeField
                      id={`hours-${day}-closes`}
                      label={t("fields.closesOn", { day: dayName })}
                      hideLabel
                      error={rowErrors?.closesAt?.message}
                      {...register(`openingHours.${i}.closesAt`)}
                    />
                  </div>
                )}
                <Button
                  type="button"
                  variant="ghost"
                  size="sm"
                  className="justify-self-start text-muted-foreground"
                  onClick={() => copyToAll(i)}
                  aria-label={t("copyToAllLabel", { day: dayName })}
                  title={t("copyToAllLabel", { day: dayName })}
                >
                  <CopyCheck /> <span className="sm:sr-only lg:not-sr-only">{t("copyToAll")}</span>
                </Button>
              </li>
            );
          })}
        </ul>
      </SettingsCard>

      <SettingsCard
        icon={<CalendarClock />}
        title={t("special.title")}
        description={t("special.hint", { days: MAX_SPECIAL_RANGE_DAYS })}
        action={
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={addPeriod}
            disabled={special.fields.length >= MAX_SPECIAL_HOURS}
          >
            <Plus /> {t("special.add")}
          </Button>
        }
      >
        <FormError message={specialRootError} />
        {special.fields.length === 0 ? (
          <p className="rounded-xl border border-dashed p-4 text-center text-sm text-muted-foreground">
            {t("special.empty")}
          </p>
        ) : (
          <>
            <p className="text-xs text-muted-foreground">
              {t("special.count", {
                count: f.number(special.fields.length),
                max: f.number(MAX_SPECIAL_HOURS),
              })}
            </p>
            <ol className="grid gap-4">
              {special.fields.map((field, i) => {
                const row = periods[i] ?? field;
                const rowErrors = errors.specialHours?.[i];
                const prefix = `special-${field.id}`;
                const number = f.number(i + 1);
                const ended = !!row.endDate && row.endDate < today;
                return (
                  <li key={field.id} className="grid gap-4 rounded-xl border p-4">
                    <div className="flex items-center justify-between gap-3">
                      <p className="flex items-center gap-2 text-sm font-medium">
                        {t("special.rowTitle", { number })}
                        {ended && <Badge variant="secondary">{t("special.ended")}</Badge>}
                      </p>
                      <Button
                        type="button"
                        variant="ghost"
                        size="icon"
                        className="text-muted-foreground hover:text-destructive"
                        onClick={() => special.remove(i)}
                        aria-label={t("special.remove", { number })}
                        title={t("special.remove", { number })}
                      >
                        <Trash2 />
                      </Button>
                    </div>

                    <div className="grid gap-4 sm:grid-cols-2">
                      <FormField
                        id={`${prefix}-start`}
                        label={t("special.startDate")}
                        error={rowErrors?.startDate?.message}
                      >
                        <Input
                          {...fieldProps(`${prefix}-start`, rowErrors?.startDate?.message)}
                          type="date"
                          dir="ltr"
                          {...register(`specialHours.${i}.startDate`)}
                        />
                      </FormField>
                      <FormField
                        id={`${prefix}-end`}
                        label={t("special.endDate")}
                        error={rowErrors?.endDate?.message}
                      >
                        <Input
                          {...fieldProps(`${prefix}-end`, rowErrors?.endDate?.message)}
                          type="date"
                          dir="ltr"
                          min={row.startDate || undefined}
                          {...register(`specialHours.${i}.endDate`)}
                        />
                      </FormField>
                      <FormField
                        id={`${prefix}-labelEn`}
                        label={t("special.labelEn")}
                        error={rowErrors?.labelEn?.message}
                      >
                        <Input
                          {...fieldProps(`${prefix}-labelEn`, rowErrors?.labelEn?.message)}
                          dir="ltr"
                          lang="en"
                          maxLength={SPECIAL_LABEL_MAX}
                          placeholder={t("special.labelEnPlaceholder")}
                          {...register(`specialHours.${i}.labelEn`)}
                        />
                      </FormField>
                      <FormField
                        id={`${prefix}-labelAr`}
                        label={t("special.labelAr")}
                        error={rowErrors?.labelAr?.message}
                      >
                        <Input
                          {...fieldProps(`${prefix}-labelAr`, rowErrors?.labelAr?.message)}
                          dir="rtl"
                          lang="ar"
                          maxLength={SPECIAL_LABEL_MAX}
                          placeholder={t("special.labelArPlaceholder")}
                          {...register(`specialHours.${i}.labelAr`)}
                        />
                      </FormField>
                    </div>

                    <div className="grid gap-4 sm:grid-cols-[auto_1fr] sm:items-start">
                      <div className="flex items-center gap-2 sm:pt-1.5">
                        <Controller
                          control={control}
                          name={`specialHours.${i}.closed`}
                          render={({ field: closed }) => (
                            <Switch
                              id={`${prefix}-open`}
                              checked={!closed.value}
                              onCheckedChange={(open) => {
                                closed.onChange(!open);
                                // Opening a closed period: start from usual hours instead of empty boxes.
                                if (open && !getValues(`specialHours.${i}.opensAt`)) {
                                  setValue(`specialHours.${i}.opensAt`, "10:00");
                                  setValue(`specialHours.${i}.closesAt`, "18:00");
                                }
                              }}
                            />
                          )}
                        />
                        <Label
                          htmlFor={`${prefix}-open`}
                          className="text-sm font-normal text-muted-foreground"
                        >
                          {row.closed ? t("special.closed") : t("special.open")}
                        </Label>
                      </div>
                      {!row.closed && (
                        <div className="grid grid-cols-2 gap-3 sm:max-w-sm">
                          <TimeField
                            id={`${prefix}-opens`}
                            label={t("fields.opens")}
                            error={rowErrors?.opensAt?.message}
                            {...register(`specialHours.${i}.opensAt`)}
                          />
                          <TimeField
                            id={`${prefix}-closes`}
                            label={t("fields.closes")}
                            error={rowErrors?.closesAt?.message}
                            {...register(`specialHours.${i}.closesAt`)}
                          />
                        </div>
                      )}
                    </div>
                  </li>
                );
              })}
            </ol>
          </>
        )}
      </SettingsCard>

      <SaveBar dirty={isDirty} pending={save.isPending} onDiscard={() => reset()} />
    </form>
  );
}
