"use client";

import { useMemo } from "react";
import { useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { KeyRound, Loader2, ShieldAlert } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Avatar, AvatarFallback, AvatarImage } from "@/components/ui/avatar";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { FormField, fieldProps } from "@/components/shared/form-field";
import { PageHeader } from "@/components/shared/page-header";
import { PasswordInput } from "@/components/shared/password-input";
import { QueryError } from "@/components/shared/query-error";
import { AccountPhotoCard } from "@/features/account/components/account-photo-card";
import { AccountProfileForm } from "@/features/account/components/account-profile-form";
import { useMyAccount } from "@/features/account/queries";
import { changePassword } from "@/features/auth/api";
import { FormError } from "@/features/auth/components/auth-heading";
import { PasswordChecklist } from "@/features/auth/components/password-checklist";
import { useAuth, useStartSession } from "@/features/auth/hooks";
import { changePasswordSchema, type ChangePasswordValues } from "@/features/auth/schemas";
import { useGymName } from "@/features/gym/gym-context";
import { applyServerErrors } from "@/lib/form-errors";
import { initialsOf } from "@/lib/format";
import { roleKey, type Area } from "@/lib/roles";
import type { CurrentUserResponse } from "@/types";

const EMPTY: ChangePasswordValues = { currentPassword: "", newPassword: "", confirmPassword: "" };

function ChangePasswordCard({ temporary }: { temporary: boolean }) {
  const t = useTranslations("Account.password");
  const tFields = useTranslations("Auth.fields");
  const tValidation = useTranslations("Validation");
  const startSession = useStartSession();
  const schema = useMemo(() => changePasswordSchema(tValidation), [tValidation]);
  const {
    register,
    handleSubmit,
    setError,
    reset,
    control,
    formState: { errors, isSubmitting },
  } = useForm<ChangePasswordValues>({
    resolver: zodResolver(schema),
    defaultValues: EMPTY,
  });
  const newPassword = useWatch({ control, name: "newPassword" });

  const onSubmit = async (values: ChangePasswordValues) => {
    try {
      // The API signs out every other device and gives this one a fresh session. Its user has
      // mustChangePassword = false, so saving it unlocks the rest of the app at once (no reload).
      const auth = await changePassword({
        currentPassword: values.currentPassword,
        newPassword: values.newPassword,
      });
      startSession(auth);
      reset(EMPTY);
      toast.success(temporary ? t("successTemporary") : t("success"));
    } catch (error) {
      applyServerErrors(error, setError, ["currentPassword", "newPassword"], {
        codes: { "Auth.WrongCurrentPassword": "currentPassword" },
      });
    }
  };

  return (
    <Card id="change-password" className={temporary ? "border-warning/50" : undefined}>
      <CardHeader>
        <CardTitle>{t("title")}</CardTitle>
        <CardDescription>{t("description")}</CardDescription>
      </CardHeader>
      <CardContent>
        <form onSubmit={handleSubmit(onSubmit)} noValidate className="grid max-w-md gap-5">
          <FormError message={errors.root?.server?.message} />

          <FormField
            id="currentPassword"
            label={temporary ? tFields("temporaryPassword") : tFields("currentPassword")}
            error={errors.currentPassword?.message}
          >
            <PasswordInput
              {...fieldProps("currentPassword", errors.currentPassword?.message)}
              autoComplete="current-password"
              autoFocus={temporary}
              {...register("currentPassword")}
            />
          </FormField>

          <FormField
            id="newPassword"
            label={tFields("newPassword")}
            error={errors.newPassword?.message}
            description={<PasswordChecklist value={newPassword} />}
          >
            <PasswordInput
              {...fieldProps("newPassword", errors.newPassword?.message, true)}
              autoComplete="new-password"
              {...register("newPassword")}
            />
          </FormField>

          <FormField
            id="confirmPassword"
            label={tFields("confirmNewPassword")}
            error={errors.confirmPassword?.message}
          >
            <PasswordInput
              {...fieldProps("confirmPassword", errors.confirmPassword?.message)}
              autoComplete="new-password"
              {...register("confirmPassword")}
            />
          </FormField>

          <Button type="submit" className="h-10 w-fit px-5" disabled={isSubmitting}>
            {isSubmitting ? <Loader2 className="animate-spin" /> : <KeyRound />}
            {isSubmitting ? t("submitting") : t("submit")}
          </Button>
        </form>
      </CardContent>
    </Card>
  );
}

/** Who is signed in: photo (or initials), name, email and role. Read from the session, so it's instant. */
function IdentityCard({ user }: { user: CurrentUserResponse }) {
  const tRoles = useTranslations("Roles");
  return (
    <Card>
      <CardContent className="flex flex-wrap items-center gap-4">
        <Avatar className="size-14">
          {user.photoUrl && (
            <AvatarImage src={user.photoUrl} alt={user.fullName} className="object-cover" />
          )}
          <AvatarFallback className="bg-primary text-lg font-semibold text-primary-foreground">
            {initialsOf(user.fullName)}
          </AvatarFallback>
        </Avatar>
        <div className="min-w-0 flex-1">
          {/* The name is shown exactly as stored; dir="auto" lets it read in its own direction. */}
          <p className="truncate text-lg font-semibold" dir="auto">
            {user.fullName}
          </p>
          <p className="truncate text-sm text-muted-foreground" dir="ltr">
            {user.email}
          </p>
        </div>
        <Badge variant="secondary">{tRoles(roleKey(user.roles))}</Badge>
      </CardContent>
    </Card>
  );
}

/** The photo and the profile form, once GET /api/account has answered. */
function ProfileCards({ area }: { area: Area }) {
  const t = useTranslations("Account");
  const account = useMyAccount();

  if (account.isPending) {
    return (
      <div className="grid gap-6 lg:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
        <Skeleton className="h-80 rounded-xl" />
        <Skeleton className="h-80 rounded-xl" />
      </div>
    );
  }
  if (account.isError) {
    return (
      <QueryError
        title={t("loadError")}
        error={account.error}
        onRetry={() => void account.refetch()}
        retrying={account.isFetching}
      />
    );
  }

  const profile = account.data;
  return (
    // Two columns on wide screens; on phones everything stacks in reading order.
    <div className="grid gap-6 lg:grid-cols-[minmax(0,2fr)_minmax(0,3fr)] lg:items-start">
      <AccountPhotoCard name={profile.fullName} photoUrl={profile.photoUrl} area={area} />
      <AccountProfileForm profile={profile} />
    </div>
  );
}

/**
 * /account, shared by every role: who you are, your name and photo (and bio for trainers), and
 * changing your password. Accounts with a temporary password land here first (see AppShell) and
 * can't open anything else until they choose their own, so the password form comes first for them.
 */
export function AccountSettings() {
  const t = useTranslations("Account");
  const gym = useGymName();
  const { user, area } = useAuth();
  if (!user || !area) return null;

  const temporary = user.mustChangePassword;

  return (
    <div className="space-y-6">
      <PageHeader title={t("title")} description={t("description", { gym })} />

      {temporary && (
        <Alert className="border-warning/50 bg-warning/10" role="alert">
          <ShieldAlert />
          <AlertTitle>{t("mustChange.title")}</AlertTitle>
          <AlertDescription>{t("mustChange.body")}</AlertDescription>
        </Alert>
      )}

      {temporary ? (
        <ChangePasswordCard temporary />
      ) : (
        <>
          <IdentityCard user={user} />
          <ProfileCards area={area} />
          <ChangePasswordCard temporary={false} />
        </>
      )}
    </div>
  );
}
