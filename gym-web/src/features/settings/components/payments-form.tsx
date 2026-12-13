"use client";

import { useMemo } from "react";
import {
  Controller,
  useForm,
  useWatch,
  type Control,
  type FieldErrors,
  type UseFormRegister,
} from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { Landmark, MessageSquareText, Smartphone, Wallet } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Skeleton } from "@/components/ui/skeleton";
import { Switch } from "@/components/ui/switch";
import { Textarea } from "@/components/ui/textarea";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import { QueryError } from "@/components/shared/query-error";
import {
  SaveBar,
  SettingsCard,
  useReportDirty,
  type SectionFormProps,
} from "@/features/settings/components/settings-ui";
import {
  BANK_DETAILS_MAX,
  INSTAPAY_ADDRESS_MAX,
  PAYMENT_NOTES_MAX,
  PAYMENT_SETTINGS_FIELDS,
  paymentSettingsSchema,
  toPaymentSettingsRequest,
  toPaymentSettingsValues,
  usePaymentSettings,
  useUpdatePaymentSettings,
  WALLET_NUMBERS_MAX,
  type PaymentSettingsDto,
  type PaymentSettingsValues,
} from "@/features/settings/payment-settings";
import { useFormat } from "@/hooks/use-format";
import { applyServerErrors } from "@/lib/form-errors";

type TextName = Exclude<
  (typeof PAYMENT_SETTINGS_FIELDS)[number],
  "instaPayEnabled" | "walletEnabled" | "bankTransferEnabled"
>;
type SwitchName = "instaPayEnabled" | "walletEnabled" | "bankTransferEnabled";

/**
 * The "Payments" settings section: the transfer methods members can use on the "Pay for a plan"
 * page and the details they need (GET/PUT /api/settings/payments). Loads its own data.
 */
export function PaymentsSettingsSection({ onDirtyChange }: SectionFormProps) {
  const t = useTranslations("PaymentSettings");
  const settings = usePaymentSettings();

  if (settings.isPending) {
    return (
      <div className="grid gap-6 lg:grid-cols-2">
        {Array.from({ length: 4 }, (_, i) => (
          <Skeleton key={i} className="h-56 rounded-xl" />
        ))}
      </div>
    );
  }
  if (settings.isError) {
    return (
      <QueryError
        title={t("loadError")}
        error={settings.error}
        onRetry={settings.refetch}
        retrying={settings.isFetching}
      />
    );
  }
  return <PaymentsForm settings={settings.data} onDirtyChange={onDirtyChange} />;
}

function PaymentsForm({
  settings,
  onDirtyChange,
}: { settings: PaymentSettingsDto } & SectionFormProps) {
  const t = useTranslations("PaymentSettings");
  const tErrors = useTranslations("PaymentSettings.errors");
  const save = useUpdatePaymentSettings();
  const schema = useMemo(() => paymentSettingsSchema(tErrors), [tErrors]);

  const {
    register,
    handleSubmit,
    setError,
    reset,
    control,
    formState: { errors, isDirty },
  } = useForm<PaymentSettingsValues>({
    resolver: zodResolver(schema),
    defaultValues: toPaymentSettingsValues(settings),
  });
  useReportDirty(isDirty, onDirtyChange);

  const onSubmit = async (values: PaymentSettingsValues) => {
    try {
      const saved = await save.mutateAsync(toPaymentSettingsRequest(values));
      reset(toPaymentSettingsValues(saved));
      toast.success(t("saved"), { description: t("savedBody") });
    } catch (error) {
      applyServerErrors(error, setError, PAYMENT_SETTINGS_FIELDS);
    }
  };

  const box = { control, register, errors };

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-6">
      <FormError message={errors.root?.server?.message} />
      <p className="text-sm text-muted-foreground">{t("intro")}</p>

      <div className="grid gap-6 lg:grid-cols-2">
        <SettingsCard
          icon={<Smartphone />}
          title={t("instaPay.title")}
          description={t("instaPay.hint")}
          action={
            <MethodSwitch name="instaPayEnabled" control={control} label={t("instaPay.enabled")} />
          }
        >
          <TextBox
            {...box}
            name="instaPayAddress"
            label={t("instaPay.address")}
            hint={t("instaPay.addressHint")}
            placeholder={t("instaPay.addressPlaceholder")}
            max={INSTAPAY_ADDRESS_MAX}
            dir="ltr"
          />
        </SettingsCard>

        <SettingsCard
          icon={<Wallet />}
          title={t("wallet.title")}
          description={t("wallet.hint")}
          action={
            <MethodSwitch name="walletEnabled" control={control} label={t("wallet.enabled")} />
          }
        >
          <TextBox
            {...box}
            name="walletNumbers"
            label={t("wallet.numbers")}
            hint={t("wallet.numbersHint")}
            placeholder={t("wallet.numbersPlaceholder")}
            max={WALLET_NUMBERS_MAX}
            rows={4}
            dir="auto"
          />
        </SettingsCard>

        <SettingsCard
          icon={<Landmark />}
          title={t("bank.title")}
          description={t("bank.hint")}
          action={
            <MethodSwitch name="bankTransferEnabled" control={control} label={t("bank.enabled")} />
          }
        >
          <TextBox
            {...box}
            name="bankDetailsEn"
            label={t("bank.detailsEn")}
            placeholder={t("bank.detailsPlaceholder")}
            max={BANK_DETAILS_MAX}
            rows={4}
            dir="ltr"
            lang="en"
          />
          <TextBox
            {...box}
            name="bankDetailsAr"
            label={t("bank.detailsAr")}
            max={BANK_DETAILS_MAX}
            rows={4}
            dir="rtl"
            lang="ar"
          />
        </SettingsCard>

        <SettingsCard
          icon={<MessageSquareText />}
          title={t("notes.title")}
          description={t("notes.hint")}
        >
          <TextBox
            {...box}
            name="paymentNotesEn"
            label={t("notes.en")}
            max={PAYMENT_NOTES_MAX}
            rows={3}
            dir="ltr"
            lang="en"
          />
          <TextBox
            {...box}
            name="paymentNotesAr"
            label={t("notes.ar")}
            max={PAYMENT_NOTES_MAX}
            rows={3}
            dir="rtl"
            lang="ar"
          />
        </SettingsCard>
      </div>

      <SaveBar dirty={isDirty} pending={save.isPending} onDiscard={() => reset()} />
    </form>
  );
}

/** The on/off switch of one method, in the card header. */
function MethodSwitch({
  name,
  control,
  label,
}: {
  name: SwitchName;
  control: Control<PaymentSettingsValues>;
  label: string;
}) {
  const t = useTranslations("PaymentSettings");
  const id = `payments-${name}`;
  return (
    <Controller
      control={control}
      name={name}
      render={({ field }) => (
        <div className="flex items-center gap-2">
          <Label htmlFor={id} className="text-sm text-muted-foreground">
            <span className="sr-only">{label}: </span>
            {field.value ? t("on") : t("off")}
          </Label>
          <Switch id={id} checked={field.value} onCheckedChange={field.onChange} />
        </div>
      )}
    />
  );
}

/** One text of the form with a live "12 / 300" counter (or its hint while empty). */
function TextBox({
  name,
  label,
  hint,
  placeholder,
  max,
  rows,
  dir,
  lang,
  control,
  register,
  errors,
}: {
  name: TextName;
  label: string;
  hint?: string;
  placeholder?: string;
  max: number;
  rows?: number;
  dir: "ltr" | "rtl" | "auto";
  lang?: "en" | "ar";
  control: Control<PaymentSettingsValues>;
  register: UseFormRegister<PaymentSettingsValues>;
  errors: FieldErrors<PaymentSettingsValues>;
}) {
  const t = useTranslations("PaymentSettings");
  const f = useFormat();
  const length = useWatch({ control, name }).length;
  const id = `payments-${name}`;
  const error = errors[name]?.message;
  const common = {
    ...fieldProps(id, error, true),
    dir,
    lang,
    placeholder,
    maxLength: max,
    ...register(name),
  };
  const count = t("count", { count: f.number(length), max: f.number(max) });

  return (
    <FormField
      id={id}
      label={label}
      error={error}
      description={hint ? `${hint} · ${count}` : count}
    >
      {rows ? <Textarea rows={rows} {...common} /> : <Input {...common} />}
    </FormField>
  );
}
