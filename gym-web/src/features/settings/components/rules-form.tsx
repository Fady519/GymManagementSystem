"use client";

import { useMemo } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { BellRing, CalendarClock, CalendarPlus, Snowflake } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Input } from "@/components/ui/input";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import {
  SaveBar,
  SettingsCard,
  useReportDirty,
  type SectionFormProps,
} from "@/features/settings/components/settings-ui";
import { useUpdateBusinessRules } from "@/features/settings/queries";
import {
  RULE_FIELDS,
  RULE_LIMITS,
  rulesSchema,
  toRulesRequest,
  toRulesValues,
  type RulesValues,
} from "@/features/settings/schemas";
import { applyServerErrors } from "@/lib/form-errors";
import type { BusinessRulesDto, GymSettingsResponse } from "@/types";

const CLASS_RULES = [
  "maxSessionCapacity",
  "minSessionMinutes",
  "maxSessionMinutes",
  "cancellationDeadlineHours",
] as const satisfies readonly (keyof BusinessRulesDto)[];
const FREEZE_RULES = [
  "minFreezeDays",
  "maxFreezeDays",
  "maxTotalFreezeDays",
] as const satisfies readonly (keyof BusinessRulesDto)[];

/**
 * Class limits, the cancellation deadline, freeze limits, how far ahead a new membership may start
 * and the expiry reminder (PUT /api/settings/rules).
 */
export function RulesForm({
  settings,
  onDirtyChange,
}: { settings: GymSettingsResponse } & SectionFormProps) {
  const t = useTranslations("GymSettings");
  const tErrors = useTranslations("GymSettings.errors");
  const tValidation = useTranslations("Validation");
  const save = useUpdateBusinessRules();
  const schema = useMemo(() => rulesSchema(tErrors, tValidation), [tErrors, tValidation]);

  const {
    register,
    handleSubmit,
    setError,
    reset,
    formState: { errors, isDirty },
  } = useForm<RulesValues>({
    resolver: zodResolver(schema),
    defaultValues: toRulesValues(settings.rules),
  });
  useReportDirty(isDirty, onDirtyChange);

  const onSubmit = async (values: RulesValues) => {
    try {
      const { saved, live } = await save.mutateAsync(toRulesRequest(values));
      reset(toRulesValues(saved.rules));
      toast.success(t("savedRules"), { description: live ? t("savedLive") : t("savedSoon") });
    } catch (error) {
      applyServerErrors(error, setError, RULE_FIELDS);
    }
  };

  const numberField = (name: keyof BusinessRulesDto) => {
    const id = `rules-${name}`;
    const error = errors[name]?.message;
    const { min, max } = RULE_LIMITS[name];
    return (
      <FormField
        key={name}
        id={id}
        label={t(`rules.fields.${name}.label`)}
        error={error}
        description={t(`rules.fields.${name}.hint`, { min, max })}
      >
        <Input
          {...fieldProps(id, error, true)}
          inputMode="numeric"
          dir="ltr"
          maxLength={3}
          className="sm:max-w-32"
          {...register(name)}
        />
      </FormField>
    );
  };

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-6">
      <FormError message={errors.root?.server?.message} />
      <p className="text-sm text-muted-foreground">{t("rules.intro")}</p>

      <div className="grid gap-6 lg:grid-cols-2">
        <SettingsCard
          icon={<CalendarClock />}
          title={t("rules.classes")}
          description={t("rules.classesHint")}
        >
          {CLASS_RULES.map(numberField)}
        </SettingsCard>
        <SettingsCard
          icon={<Snowflake />}
          title={t("rules.freezes")}
          description={t("rules.freezesHint")}
        >
          {FREEZE_RULES.map(numberField)}
        </SettingsCard>
        <SettingsCard
          icon={<BellRing />}
          title={t("rules.reminders")}
          description={t("rules.remindersHint")}
        >
          {numberField("expiryReminderDays")}
        </SettingsCard>
        <SettingsCard
          icon={<CalendarPlus />}
          title={t("rules.memberships")}
          description={t("rules.membershipsHint")}
        >
          {numberField("maxStartDelayDays")}
        </SettingsCard>
      </div>

      <SaveBar dirty={isDirty} pending={save.isPending} onDiscard={() => reset()} />
    </form>
  );
}
