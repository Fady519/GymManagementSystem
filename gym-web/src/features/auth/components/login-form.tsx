"use client";

import { useMemo } from "react";
import { useSearchParams } from "next/navigation";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { Loader2, LogIn } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { FormField, fieldProps } from "@/components/shared/form-field";
import { PasswordInput } from "@/components/shared/password-input";
import { login } from "@/features/auth/api";
import { AuthHeading, FormError } from "@/features/auth/components/auth-heading";
import { homeAfterSignIn, signIn } from "@/features/auth/session";
import { useGymName } from "@/features/gym/gym-context";
import { loginSchema, type LoginValues } from "@/features/auth/schemas";
import { demoLogins } from "@/lib/demo";
import { applyServerErrors } from "@/lib/form-errors";
import { preferredLanguage } from "@/lib/localized";
import { Link, useRouter } from "@/i18n/navigation";

export function LoginForm() {
  const t = useTranslations("Auth");
  const tValidation = useTranslations("Validation");
  const locale = useLocale();
  const gym = useGymName();
  const router = useRouter();
  const params = useSearchParams();
  const next = params.get("next");
  // Built from the current language's messages, rebuilt only when the language changes.
  const schema = useMemo(() => loginSchema(tValidation), [tValidation]);
  const {
    register,
    handleSubmit,
    setError,
    setValue,
    formState: { errors, isSubmitting, isSubmitSuccessful },
  } = useForm<LoginValues>({
    resolver: zodResolver(schema),
    // ?email= is set after an invite or a password reset, so only the password is left to type.
    defaultValues: { email: params.get("email") ?? "", password: "" },
  });

  const onSubmit = async (values: LoginValues) => {
    try {
      // The page language becomes the language of the user's emails (reminders, receipts...).
      const auth = await signIn(() =>
        login({ ...values, preferredLanguage: preferredLanguage(locale) }),
      );
      // Where to go is decided by the roles in THIS answer, never by an earlier session.
      router.replace(homeAfterSignIn(auth.user, next));
    } catch (error) {
      // e.g. Auth.InvalidCredentials -> "Email or password is incorrect." in the visitor's language.
      applyServerErrors(error, setError, ["email", "password"]);
    }
  };

  const demo = demoLogins;

  // Stay disabled after success too: the redirect takes a moment.
  const busy = isSubmitting || isSubmitSuccessful;

  return (
    <>
      <AuthHeading title={t("login.title")} description={t("login.description")} />

      <form onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-5">
        <FormError message={errors.root?.server?.message} />

        <FormField id="email" label={t("fields.email")} error={errors.email?.message}>
          <Input
            {...fieldProps("email", errors.email?.message)}
            type="email"
            dir="ltr"
            autoComplete="email"
            placeholder={t("fields.emailPlaceholder")}
            {...register("email")}
          />
        </FormField>

        <FormField
          id="password"
          label={t("fields.password")}
          error={errors.password?.message}
          labelAction={
            <Link
              href="/forgot-password"
              className="text-sm font-medium text-primary underline-offset-4 hover:underline"
            >
              {t("login.forgot")}
            </Link>
          }
        >
          <PasswordInput
            {...fieldProps("password", errors.password?.message)}
            autoComplete="current-password"
            {...register("password")}
          />
        </FormField>

        <Button type="submit" size="lg" className="mt-1 h-11 w-full" disabled={busy}>
          {busy ? <Loader2 className="animate-spin" /> : <LogIn className="rtl:rotate-180" />}
          {busy ? t("login.submitting") : t("login.submit")}
        </Button>
      </form>

      {demo && (
        <div
          className="mt-6 grid gap-2 rounded-xl border border-dashed p-4"
          data-testid="demo-logins"
        >
          <p className="text-sm font-medium">{t("login.demoTitle")}</p>
          <p className="text-xs text-muted-foreground">{t("login.demoHint")}</p>
          <div className="grid gap-2 sm:grid-cols-2">
            {(["owner", "staff"] as const).map((who) => (
              <Button
                key={who}
                type="button"
                variant="outline"
                disabled={busy}
                onClick={() => {
                  setValue("email", demo[who]);
                  setValue("password", demo.password);
                  void handleSubmit(onSubmit)();
                }}
              >
                {t(who === "owner" ? "login.demoOwner" : "login.demoStaff")}
              </Button>
            ))}
          </div>
        </div>
      )}

      <p className="mt-8 text-center text-sm text-muted-foreground">
        {t("login.noAccount", { gym })}{" "}
        <Link
          href="/register"
          className="font-medium text-primary underline-offset-4 hover:underline"
        >
          {t("login.createAccount")}
        </Link>
      </p>
    </>
  );
}
