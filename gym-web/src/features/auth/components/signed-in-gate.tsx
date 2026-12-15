"use client";

import { useEffect, useRef, useState } from "react";
import { useSearchParams } from "next/navigation";
import { Info, Loader2, LogOut, UserRound } from "lucide-react";
import { useTranslations } from "next-intl";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Avatar, AvatarFallback, AvatarImage } from "@/components/ui/avatar";
import { Button } from "@/components/ui/button";
import { AuthHeading } from "@/features/auth/components/auth-heading";
import { FormSkeleton } from "@/features/auth/components/form-skeleton";
import { useAuth } from "@/features/auth/hooks";
import { homeAfterSignIn, signOut } from "@/features/auth/session";
import { useHydrated } from "@/hooks/use-hydrated";
import { Link } from "@/i18n/navigation";
import { isolate, isolateLtr } from "@/lib/bidi";
import { initialsOf } from "@/lib/format";
import type { CurrentUserResponse } from "@/types";

/**
 * What a signed-in visitor sees on a page meant for signing in as someone (else):
 * - "confirm" (login, register, forgot password): "You're signed in as X. Sign out first", with
 *   "Sign out and continue" and "Go to my account". Nothing happens silently.
 * - "invite" / "reset" (links from an email, usually meant for ANOTHER person, e.g. the admin
 *   opening the invite link of the member they just created): the current session is ended at once,
 *   and a note above the form says whose session it was.
 *
 * The choice is made ONCE, when the session check is done. Afterwards the form owns the page:
 * when it signs someone in, it redirects by itself and this gate doesn't jump to the "signed in" step.
 */
type GateMode = "confirm" | "invite" | "reset";

type Phase = "checking" | "signedIn" | "signingOut" | "form";

export function SignedInGate({
  mode,
  fields,
  children,
}: {
  mode: GateMode;
  /** Number of fields in the skeleton shown while checking. */
  fields: number;
  children: React.ReactNode;
}) {
  const t = useTranslations("Auth");
  const { status, user } = useAuth();
  // The server renders the skeleton; the session check can finish before this piece hydrates, so
  // the decision waits for hydration (otherwise React reports a hydration mismatch, error #418).
  const hydrated = useHydrated();
  const [phase, setPhase] = useState<Phase>("checking");
  // The user who was signed in when the page opened (for the messages).
  const [previous, setPrevious] = useState<CurrentUserResponse | null>(null);
  // Only for the "invite"/"reset" note: shown once the old session was ended for this form.
  const [signedOutOf, setSignedOutOf] = useState<string | null>(null);
  const started = useRef(false);

  // Decide once, during render (React's "adjust state when props change" pattern, no extra effect).
  if (phase === "checking" && hydrated && status !== "unknown") {
    if (status === "authenticated" && user) {
      setPrevious(user);
      setPhase(mode === "confirm" ? "signedIn" : "signingOut");
    } else {
      setPhase("form");
    }
  }
  // Signed out meanwhile (another tab, or the session expired): just show the form.
  if (phase === "signedIn" && status === "anonymous") setPhase("form");

  // Email links end the current session on their own.
  useEffect(() => {
    if (phase !== "signingOut" || mode === "confirm" || started.current) return;
    started.current = true;
    void signOut().finally(() => {
      setSignedOutOf(previous?.fullName ?? null);
      setPhase("form");
    });
  }, [phase, mode, previous]);

  if (phase === "checking") return <FormSkeleton fields={fields} />;

  if (phase === "signingOut") {
    return (
      <div className="flex min-h-64 flex-col items-center justify-center gap-3 text-center">
        <Loader2 className="size-6 animate-spin text-primary" />
        <p className="text-sm text-muted-foreground" role="status">
          {mode === "confirm" ? t("signedIn.signingOut") : t("signedOut.signingOut")}
        </p>
      </div>
    );
  }

  if (phase === "signedIn" && previous) {
    return (
      <SignedInStep
        user={previous}
        onSignOut={async () => {
          setPhase("signingOut");
          await signOut();
          setPhase("form");
        }}
      />
    );
  }

  return (
    <>
      {signedOutOf && mode !== "confirm" && (
        <Alert className="mb-6" role="status">
          <Info />
          <AlertDescription>
            {t(`signedOut.${mode}`, { name: isolate(signedOutOf) })}
          </AlertDescription>
        </Alert>
      )}
      {children}
    </>
  );
}

/** "You're signed in as X (email). To continue, sign out first." */
function SignedInStep({
  user,
  onSignOut,
}: {
  user: CurrentUserResponse;
  onSignOut: () => Promise<void>;
}) {
  const t = useTranslations("Auth.signedIn");
  const next = useSearchParams().get("next");

  return (
    <div data-testid="signed-in-step">
      <AuthHeading title={t("title")} description={t("subtitle")} />

      <div className="flex items-center gap-3 rounded-xl border bg-muted/40 p-4">
        <Avatar className="size-11">
          {user.photoUrl && <AvatarImage src={user.photoUrl} alt="" className="object-cover" />}
          <AvatarFallback className="bg-primary text-sm font-semibold text-primary-foreground">
            {initialsOf(user.fullName)}
          </AvatarFallback>
        </Avatar>
        <div className="min-w-0">
          <p className="truncate font-semibold" dir="auto">
            {user.fullName}
          </p>
          <p className="truncate text-sm text-muted-foreground" dir="ltr">
            {user.email}
          </p>
        </div>
      </div>

      <p className="mt-5 text-sm text-muted-foreground">
        {t("description", { name: isolate(user.fullName), email: isolateLtr(user.email) })}
      </p>

      <div className="mt-6 grid gap-3">
        <Button size="lg" className="h-11 w-full" onClick={() => void onSignOut()}>
          <LogOut className="rtl:-scale-x-100" />
          {t("signOut")}
        </Button>
        <Button size="lg" variant="outline" className="h-11 w-full" asChild>
          <Link href={homeAfterSignIn(user, next)}>
            <UserRound />
            {t("goToAccount")}
          </Link>
        </Button>
      </div>
    </div>
  );
}
