"use client";

import { useState } from "react";
import { Controller, useFormContext, useWatch } from "react-hook-form";
import { Check, Copy, KeyRound, Loader2, Sparkles } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { z } from "zod";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import { PasswordChecklist } from "@/features/auth/components/password-checklist";
import { PASSWORD_MIN } from "@/features/auth/schemas";
import { apiErrorMessage } from "@/lib/api-error";
import { isolate } from "@/lib/bidi";
import { cn } from "@/lib/utils";
import type { ValidationText } from "@/lib/validation";

/*
 * Temporary passwords: staff choose a password for someone (no email needed), tell them in
 * person or by phone, and the API marks the account mustChangePassword, so the person has to
 * pick their own password the first time they log in.
 */

const PASSWORD_MAX = 100;

/** Same rule as StrongPassword on the API (and the sign-up form): 8–100, upper, lower, digit. */
export function temporaryPasswordRule(t: ValidationText) {
  return z
    .string()
    .min(PASSWORD_MIN, t("passwordMin", { min: PASSWORD_MIN }))
    .max(PASSWORD_MAX, t("passwordMax", { max: PASSWORD_MAX }))
    .regex(/[A-Z]/, t("passwordUpper"))
    .regex(/[a-z]/, t("passwordLower"))
    .regex(/[0-9]/, t("passwordNumber"));
}

/** A uniformly random index below n, from the browser's crypto generator. */
function randomIndex(n: number): number {
  const buffer = new Uint32Array(1);
  // Reject the top of the range so every index is equally likely.
  const limit = Math.floor(0x1_0000_0000 / n) * n;
  do crypto.getRandomValues(buffer);
  while (buffer[0] >= limit);
  return buffer[0] % n;
}

/**
 * A strong random password that is easy to read out loud: 12 characters with upper case, lower
 * case and digits, without look-alikes (0/O, 1/l/I).
 */
export function generatePassword(length = 12): string {
  const upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
  const lower = "abcdefghijkmnpqrstuvwxyz";
  const digits = "23456789";
  const all = upper + lower + digits;
  const pick = (set: string) => set[randomIndex(set.length)];
  const chars = [pick(upper), pick(lower), pick(digits)];
  while (chars.length < length) chars.push(pick(all));
  // Shuffle so the guaranteed characters aren't always first.
  for (let i = chars.length - 1; i > 0; i--) {
    const j = randomIndex(i + 1);
    [chars[i], chars[j]] = [chars[j], chars[i]];
  }
  return chars.join("");
}

/** How a new account gets its password: an emailed invite, a temporary password, or not now. */
export const ACCOUNT_MODES = ["invite", "password", "none"] as const;
export type AccountMode = (typeof ACCOUNT_MODES)[number];
export type AccountSetupValues = { mode: AccountMode; password: string };
export const DEFAULT_ACCOUNT_SETUP: AccountSetupValues = { mode: "invite", password: "" };

/** The "account" part of a form: the password is only checked when that option is chosen. */
export function accountSetupSchema(t: ValidationText) {
  const rule = temporaryPasswordRule(t);
  return z
    .object({ mode: z.enum(ACCOUNT_MODES), password: z.string() })
    .superRefine((values, ctx) => {
      if (values.mode !== "password") return;
      const result = rule.safeParse(values.password);
      if (!result.success) {
        ctx.addIssue({
          code: "custom",
          path: ["password"],
          message: result.error.issues[0]?.message ?? "",
        });
      }
    });
}

/** The password to send, or null when the invite email (or no account) was chosen. */
export function temporaryPasswordOf(account: AccountSetupValues): string | null {
  return account.mode === "password" ? account.password : null;
}

async function copyText(text: string, okMessage: string, failMessage: string) {
  try {
    await navigator.clipboard.writeText(text);
    toast.success(okMessage);
  } catch {
    toast.error(failMessage);
  }
}

type TemporaryPasswordInputProps = {
  id: string;
  value: string;
  onChange: (value: string) => void;
  onBlur?: () => void;
  error?: string;
  autoFocus?: boolean;
};

/**
 * The password box: shown in clear text (staff have to read it to the person), with a
 * "Generate" button and the live password rules underneath.
 */
export function TemporaryPasswordInput({
  id,
  value,
  onChange,
  onBlur,
  error,
  autoFocus,
}: TemporaryPasswordInputProps) {
  const t = useTranslations("Shared.temporaryPassword");
  return (
    <FormField
      id={id}
      label={t("label")}
      error={error}
      description={<PasswordChecklist value={value} />}
    >
      <div className="flex gap-2">
        <Input
          {...fieldProps(id, error, true)}
          value={value}
          onChange={(event) => onChange(event.target.value)}
          onBlur={onBlur}
          dir="ltr"
          autoComplete="off"
          autoCapitalize="off"
          spellCheck={false}
          maxLength={PASSWORD_MAX}
          autoFocus={autoFocus}
          className="font-mono"
        />
        <Button type="button" variant="outline" onClick={() => onChange(generatePassword())}>
          <Sparkles /> {t("generate")}
        </Button>
      </div>
    </FormField>
  );
}

/**
 * Radio cards to choose how the account gets its password, plus the password box when
 * "temporary password" is picked. Reads the form from context: the values live under `account`.
 */
export function AccountSetupFieldset({
  modes,
  idPrefix,
  legend,
}: {
  /** The options to offer, in order (e.g. members can also skip the account). */
  modes: readonly AccountMode[];
  idPrefix: string;
  legend?: string;
}) {
  const t = useTranslations("Shared.accountSetup");
  const { register, control } = useFormContext<{ account: AccountSetupValues }>();
  const mode = useWatch({ control, name: "account.mode" });

  return (
    <fieldset className="grid gap-3">
      <legend className="mb-2 text-sm leading-none font-semibold">{legend ?? t("legend")}</legend>
      <div className="grid gap-2">
        {modes.map((option) => (
          <label
            key={option}
            className={cn(
              "flex cursor-pointer items-start gap-3 rounded-lg border p-3 transition-colors",
              "hover:bg-muted/50 has-checked:border-primary has-checked:bg-primary/5",
              "has-focus-visible:ring-3 has-focus-visible:ring-ring/50",
            )}
          >
            <input
              type="radio"
              value={option}
              className="mt-0.5 size-4 shrink-0 accent-primary"
              {...register("account.mode")}
            />
            <span className="grid gap-0.5">
              <span className="text-sm font-medium">{t(`${option}.title`)}</span>
              <span className="text-sm text-muted-foreground">{t(`${option}.description`)}</span>
            </span>
          </label>
        ))}
      </div>
      {mode === "password" && (
        <Controller
          control={control}
          name="account.password"
          render={({ field, fieldState }) => (
            <TemporaryPasswordInput
              id={`${idPrefix}-temp-password`}
              value={field.value}
              onChange={field.onChange}
              onBlur={field.onBlur}
              error={fieldState.error?.message}
            />
          )}
        />
      )}
    </fieldset>
  );
}

/** "Tell them this password" box with a copy button, shown after a temporary password is set. */
export function TemporaryPasswordDone({ name, password }: { name: string; password: string }) {
  const t = useTranslations("Shared.temporaryPassword");
  return (
    <Alert className="border-success/30 bg-success/5">
      <Check className="text-success" />
      <AlertTitle>{t("doneTitle")}</AlertTitle>
      <AlertDescription className="grid gap-3">
        <p>{t("doneBody", { name: isolate(name) })}</p>
        <div className="flex items-center gap-2">
          <code
            dir="ltr"
            className="flex-1 rounded-md border bg-background px-3 py-1.5 font-mono text-base text-foreground select-all"
          >
            {password}
          </code>
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => void copyText(password, t("copied"), t("copyFailed"))}
          >
            <Copy /> {t("copy")}
          </Button>
        </div>
      </AlertDescription>
    </Alert>
  );
}

type TemporaryPasswordDialogProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** The person's name, shown as typed. */
  name: string;
  /** Sends the password to the API. Throw to show the error in the dialog. */
  onSubmit: (password: string) => Promise<unknown>;
};

/** "Set a temporary password" for an existing person (creates the account if they had none). */
export function TemporaryPasswordDialog({
  open,
  onOpenChange,
  name,
  onSubmit,
}: TemporaryPasswordDialogProps) {
  const t = useTranslations("Shared.temporaryPassword");
  const tCommon = useTranslations("Common");
  const tValidation = useTranslations("Validation");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | undefined>();
  const [serverError, setServerError] = useState<string | undefined>();
  const [pending, setPending] = useState(false);
  const [done, setDone] = useState(false);

  // Start fresh every time the dialog opens (state adjusted while rendering, no effect needed).
  const [wasOpen, setWasOpen] = useState(open);
  if (open !== wasOpen) {
    setWasOpen(open);
    if (open) {
      setPassword("");
      setError(undefined);
      setServerError(undefined);
      setDone(false);
    }
  }

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    const result = temporaryPasswordRule(tValidation).safeParse(password);
    if (!result.success) {
      setError(result.error.issues[0]?.message);
      return;
    }
    setError(undefined);
    setServerError(undefined);
    setPending(true);
    try {
      await onSubmit(password);
      setDone(true);
    } catch (e) {
      setServerError(apiErrorMessage(e));
    } finally {
      setPending(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={(next) => !pending && onOpenChange(next)}>
      <DialogContent className="sm:max-w-md" showCloseButton={!pending}>
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <KeyRound className="size-5 text-primary" />
            {t("title", { name: isolate(name) })}
          </DialogTitle>
          <DialogDescription>{t("description", { name: isolate(name) })}</DialogDescription>
        </DialogHeader>

        {done ? (
          <>
            <TemporaryPasswordDone name={name} password={password} />
            <DialogFooter>
              <Button type="button" onClick={() => onOpenChange(false)}>
                {t("finish")}
              </Button>
            </DialogFooter>
          </>
        ) : (
          <form onSubmit={(event) => void submit(event)} noValidate className="grid gap-4">
            <FormError message={serverError} />
            <TemporaryPasswordInput
              id="temp-password"
              value={password}
              onChange={(value) => {
                setPassword(value);
                if (error) setError(undefined);
              }}
              error={error}
              autoFocus
            />
            <DialogFooter>
              <Button
                type="button"
                variant="outline"
                disabled={pending}
                onClick={() => onOpenChange(false)}
              >
                {tCommon("cancel")}
              </Button>
              <Button type="submit" disabled={pending}>
                {pending ? <Loader2 className="animate-spin" /> : <KeyRound />}
                {t("submit")}
              </Button>
            </DialogFooter>
          </form>
        )}
      </DialogContent>
    </Dialog>
  );
}
