"use client";

import { useMemo } from "react";
import { useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { UserRound } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { toast } from "sonner";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import { useUpdateMyAccount } from "@/features/account/queries";
import {
  accountProfileSchema,
  BIO_MAX,
  type AccountProfileValues,
} from "@/features/account/schemas";
import { ProfileSection, SaveBar } from "@/features/member-profile/components/profile-section";
import { useFormat } from "@/hooks/use-format";
import { applyServerErrors } from "@/lib/form-errors";
import { preferredLanguage } from "@/lib/localized";
import { NAME_MAX } from "@/lib/validation";
import type { AccountProfileResponse } from "@/types";

// The API reports validation errors with these keys, so they can land under the right box.
const FIELDS = ["fullName", "bioEn", "bioAr"] as const;

function toValues(profile: AccountProfileResponse): AccountProfileValues {
  return { fullName: profile.fullName, bioEn: profile.bioEn ?? "", bioAr: profile.bioAr ?? "" };
}

/**
 * The name everyone can change (PUT /api/account) and, for trainers, the short bio shown on their
 * coach card on the website, in English and in Arabic. Members and trainers share the name with
 * their gym profile, so reception sees the same name.
 */
export function AccountProfileForm({ profile }: { profile: AccountProfileResponse }) {
  const t = useTranslations("Account.profile");
  const tValidation = useTranslations("Validation");
  const f = useFormat();
  const locale = useLocale();
  const save = useUpdateMyAccount();
  const isTrainer = profile.trainerId !== null;
  const schema = useMemo(
    () => accountProfileSchema(tValidation, t("bioMax", { max: BIO_MAX })),
    [tValidation, t],
  );

  const {
    register,
    handleSubmit,
    setError,
    reset,
    control,
    formState: { errors, isDirty },
  } = useForm<AccountProfileValues>({
    resolver: zodResolver(schema),
    defaultValues: toValues(profile),
  });
  const [bioEn, bioAr] = useWatch({ control, name: ["bioEn", "bioAr"] });

  const onSubmit = async (values: AccountProfileValues) => {
    try {
      const saved = await save.mutateAsync({
        fullName: values.fullName.trim(),
        // Only trainers have a bio; empty boxes are saved as "no bio".
        bioEn: isTrainer ? values.bioEn.trim() || null : null,
        bioAr: isTrainer ? values.bioAr.trim() || null : null,
        // Emails follow the language the account is used in.
        preferredLanguage: preferredLanguage(locale),
      });
      // Start again from what the API saved, so the form is "clean" and shows the stored values.
      reset(toValues(saved));
      toast.success(t("saved"));
    } catch (error) {
      applyServerErrors(error, setError, FIELDS);
    }
  };

  const counter = (value: string) =>
    t("bioCount", { count: f.number(value.trim().length), max: f.number(BIO_MAX) });

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate>
      <ProfileSection
        icon={<UserRound />}
        title={t("title")}
        description={isTrainer ? t("hintTrainer") : t("hint")}
        footer={<SaveBar dirty={isDirty} pending={save.isPending} onDiscard={() => reset()} />}
      >
        <FormError message={errors.root?.server?.message} />

        <FormField
          id="account-name"
          label={t("fullName")}
          error={errors.fullName?.message}
          className="sm:max-w-sm"
        >
          <Input
            {...fieldProps("account-name", errors.fullName?.message)}
            autoComplete="name"
            dir="auto"
            maxLength={NAME_MAX}
            {...register("fullName")}
          />
        </FormField>

        <FormField id="account-email" label={t("email")} description={t("emailHint")}>
          <Input
            {...fieldProps("account-email", undefined, true)}
            value={profile.email}
            dir="ltr"
            readOnly
            className="bg-muted/50 sm:max-w-sm"
          />
        </FormField>

        {isTrainer && (
          <div className="grid gap-4 border-t pt-5 lg:grid-cols-2">
            <FormField
              id="account-bio-en"
              label={t("bioEn")}
              error={errors.bioEn?.message}
              description={counter(bioEn)}
            >
              <Textarea
                {...fieldProps("account-bio-en", errors.bioEn?.message, true)}
                dir="ltr"
                lang="en"
                rows={4}
                {...register("bioEn")}
              />
            </FormField>
            <FormField
              id="account-bio-ar"
              label={t("bioAr")}
              error={errors.bioAr?.message}
              description={counter(bioAr)}
            >
              <Textarea
                {...fieldProps("account-bio-ar", errors.bioAr?.message, true)}
                dir="rtl"
                lang="ar"
                rows={4}
                {...register("bioAr")}
              />
            </FormField>
          </div>
        )}
      </ProfileSection>
    </form>
  );
}
