"use client";

import { useMemo } from "react";
import { FormProvider, useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { z } from "zod";
import { Input } from "@/components/ui/input";
import { Separator } from "@/components/ui/separator";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import { FormSheet } from "@/components/shared/form-sheet";
import {
  AccountSetupFieldset,
  DEFAULT_ACCOUNT_SETUP,
  accountSetupSchema,
  temporaryPasswordOf,
} from "@/components/shared/temporary-password";
import { useCreateAdmin } from "@/features/users/queries";
import { applyServerErrors } from "@/lib/form-errors";
import { validationRules, type ValidationText } from "@/lib/validation";
import { isolate } from "@/lib/bidi";
import type { CreateAdminRequest, CreatedUserResponse } from "@/types";

const FORM_ID = "admin-form";
const FIELDS = ["fullName", "email"] as const;
const CODE_TO_FIELD = { "User.EmailTaken": "email" } as const;

/** An admin always gets a login: an invite email (default) or a temporary password. */
const ADMIN_ACCOUNT_MODES = ["invite", "password"] as const;

/** Same rules as CreateAdminRequestValidator on the API, with messages in the current language. */
function adminSchema(tValidation: ValidationText) {
  const rules = validationRules(tValidation);
  return z.object({
    fullName: rules.personName,
    email: rules.emailAddress,
    account: accountSetupSchema(tValidation),
  });
}
type AdminValues = z.infer<ReturnType<typeof adminSchema>>;

function AdminForm({ onSave }: { onSave: (body: CreateAdminRequest) => Promise<void> }) {
  const t = useTranslations("Users.form");
  const tValidation = useTranslations("Validation");
  const schema = useMemo(() => adminSchema(tValidation), [tValidation]);
  const form = useForm<AdminValues>({
    resolver: zodResolver(schema),
    defaultValues: { fullName: "", email: "", account: DEFAULT_ACCOUNT_SETUP },
  });
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = form;

  const onSubmit = async (values: AdminValues) => {
    try {
      await onSave({
        fullName: values.fullName,
        email: values.email,
        temporaryPassword: temporaryPasswordOf(values.account),
      });
    } catch (error) {
      // "Email already used" goes under the email box; anything else shows above the form.
      applyServerErrors(error, setError, FIELDS, { codes: CODE_TO_FIELD });
    }
  };

  return (
    <FormProvider {...form}>
      <form id={FORM_ID} onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-5">
        <FormError message={errors.root?.server?.message} />

        <FormField id="admin-name" label={t("name")} error={errors.fullName?.message}>
          <Input
            {...fieldProps("admin-name", errors.fullName?.message)}
            placeholder={t("namePlaceholder")}
            maxLength={50}
            autoFocus
            // Text side follows what is typed (Arabic or English); an empty box keeps the page side.
            className="[unicode-bidi:plaintext]"
            {...register("fullName")}
          />
        </FormField>

        <FormField id="admin-email" label={t("email")} error={errors.email?.message}>
          <Input
            {...fieldProps("admin-email", errors.email?.message)}
            type="email"
            dir="ltr"
            placeholder="manager@example.com"
            maxLength={100}
            {...register("email")}
          />
        </FormField>

        <Separator />
        <AccountSetupFieldset modes={ADMIN_ACCOUNT_MODES} idPrefix="admin" />
      </form>
    </FormProvider>
  );
}

/** The side panel where the Super admin adds a new Admin (invite email or temporary password). */
export function AdminFormSheet({
  open,
  onOpenChange,
  onInvited,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** Called with the answer when the admin was invited by email (shows the link if it failed). */
  onInvited: (result: CreatedUserResponse) => void;
}) {
  const t = useTranslations("Users.form");
  const create = useCreateAdmin();

  const save = async (body: CreateAdminRequest) => {
    const result = await create.mutateAsync(body);
    const name = isolate(result.user.fullName);
    if (body.temporaryPassword) {
      toast.success(t("created", { name }), { description: t("createdWithPassword", { name }) });
    } else {
      toast.success(t("created", { name }));
      onInvited(result);
    }
    onOpenChange(false);
  };

  return (
    <FormSheet
      open={open}
      onOpenChange={onOpenChange}
      title={t("title")}
      description={t("description")}
      formId={FORM_ID}
      submitLabel={t("submit")}
      submitting={create.isPending}
    >
      <AdminForm onSave={save} />
    </FormSheet>
  );
}
