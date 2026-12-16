"use client";

import { useEffect, useId, useState } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import {
  ArrowRight,
  CalendarClock,
  CheckCircle2,
  CircleDot,
  Clock,
  CreditCard,
  Hourglass,
  ImageUp,
  Info,
  ListChecks,
  Loader2,
  Store,
  X,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { useSearchParams } from "next/navigation";
import { toast } from "sonner";
import { useQueryClient } from "@tanstack/react-query";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Skeleton } from "@/components/ui/skeleton";
import { Textarea } from "@/components/ui/textarea";
import { ConfirmDialog } from "@/components/shared/confirm-dialog";
import { EmptyState } from "@/components/shared/empty-state";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import { LocalizedText } from "@/components/shared/localized-text";
import { PageHeader } from "@/components/shared/page-header";
import { QueryError } from "@/components/shared/query-error";
import { CopyButton } from "@/features/payment-requests/components/copy-button";
import { RequestStatusBadge } from "@/features/payment-requests/components/request-status-badge";
import { RequestStart } from "@/features/payment-requests/components/request-start";
import { StartDatePicker } from "@/features/memberships/components/start-date-picker";
import {
  startDateForApi,
  startDateProblem,
  useStartDateWindow,
} from "@/features/memberships/start-date";
import { memberErrorKey } from "@/features/payment-requests/errors";
import {
  myPaymentRequestKeys,
  useCancelMyPaymentRequest,
  useCreateMyPaymentRequest,
  useMyPaymentOptions,
  useStartOnlinePayment,
} from "@/features/payment-requests/queries";
import {
  NOTE_MAX,
  PROOF_TYPES,
  REFERENCE_MAX,
  paymentRequestSchema,
  proofProblem,
  type PaymentRequestValues,
} from "@/features/payment-requests/schemas";
import {
  MANUAL_METHODS,
  type ManualPaymentMethod,
  type PayablePlan,
  type PaymentOptionsResponse,
  type PaymentRequestResponse,
} from "@/features/payment-requests/types";
import { PAYMENT_METHOD_ICON, usePaymentLabels } from "@/features/payments/payment-meta";
import { useFormat } from "@/hooks/use-format";
import { useGymTime } from "@/hooks/use-gym-time";
import { useNow } from "@/hooks/use-now";
import { Link, useRouter } from "@/i18n/navigation";
import { ApiError } from "@/lib/api-error";
import { isolate } from "@/lib/bidi";
import { applyServerErrors } from "@/lib/form-errors";
import { localized, preferredLanguage, useLocalized } from "@/lib/localized";
import { toastError } from "@/lib/notify";
import { safeHttpUrl } from "@/lib/safe-url";
import { cn } from "@/lib/utils";
import type { PaymentMethod } from "@/types";

type PayChoice = ManualPaymentMethod | "Online";

/** The methods the gym switched on (with their details filled in), online last. */
function availableChoices(options: PaymentOptionsResponse): PayChoice[] {
  const enabled: Record<ManualPaymentMethod, boolean> = {
    InstaPay: options.instaPayEnabled && Boolean(options.instaPayAddress?.trim()),
    MobileWallet: options.walletEnabled && Boolean(options.walletNumbers?.trim()),
    BankTransfer:
      options.bankTransferEnabled &&
      Boolean(options.bankDetailsEn?.trim() || options.bankDetailsAr?.trim()),
  };
  const choices: PayChoice[] = MANUAL_METHODS.filter((m) => enabled[m]);
  if (options.onlineEnabled) choices.push("Online");
  return choices;
}

/** /me/pay: the member picks a plan and pays by transfer (reviewed by staff) or online by card. */
export function PayForPlan() {
  const t = useTranslations("PayForPlan");
  const options = useMyPaymentOptions();

  return (
    <div className="mx-auto max-w-4xl space-y-6">
      <PageHeader
        title={t("title")}
        description={t("description")}
        actions={
          <Button variant="outline" asChild>
            <Link href="/me/payment-requests">
              <ListChecks /> {t("myRequests")}
            </Link>
          </Button>
        }
      />

      {options.isPending ? (
        <PaySkeleton />
      ) : options.isError ? (
        <QueryError
          title={t("loadError")}
          error={options.error}
          onRetry={() => void options.refetch()}
          retrying={options.isFetching}
        />
      ) : (
        <PayContent options={options.data} />
      )}
    </div>
  );
}

function PayContent({ options }: { options: PaymentOptionsResponse }) {
  const t = useTranslations("PayForPlan");
  const f = useFormat();
  const l = useLocalized();
  const gt = useGymTime();
  const now = useNow();
  const choices = availableChoices(options);

  if (options.openRequest) return <OpenRequestCard request={options.openRequest} />;

  // One membership at a time: nothing new can be paid while the current one (active, frozen or upcoming) runs.
  if (!options.canRequest) {
    const startsAt = options.currentMembershipStartsAt;
    // Compare gym-local calendar days so a membership activated right now isn't mistaken for upcoming when
    // useNow()'s minute-floored clock sits a few seconds earlier than StartDate.
    const upcoming = startsAt !== null && now !== null && gt.dayKey(startsAt) > gt.today(now);
    const endText = options.currentMembershipEndsAt ? f.date(options.currentMembershipEndsAt) : "–";
    return (
      <Alert data-testid="one-membership-note">
        <CalendarClock />
        <AlertTitle>{upcoming ? t("active.upcomingTitle") : t("active.title")}</AlertTitle>
        <AlertDescription>
          <p>
            {upcoming
              ? t("active.upcomingBody", {
                  plan: isolate(
                    l(options.currentPlanName ?? "", options.currentPlanNameAr) ||
                      (options.currentPlanName ?? ""),
                  ),
                  date: f.date(startsAt),
                  end: endText,
                })
              : t("active.body", { date: endText })}
          </p>
          <Button variant="outline" size="sm" className="mt-2" asChild>
            <Link href="/me">{t("active.back")}</Link>
          </Button>
        </AlertDescription>
      </Alert>
    );
  }

  if (choices.length === 0) {
    return (
      <Card>
        <EmptyState icon={Store} title={t("empty.title")} description={t("empty.body")} />
      </Card>
    );
  }

  if (options.plans.length === 0) {
    return (
      <Card>
        <EmptyState icon={Info} title={t("plans.noneTitle")} description={t("plans.noneBody")} />
      </Card>
    );
  }

  return <PayForm options={options} choices={choices} />;
}

function PayForm({ options, choices }: { options: PaymentOptionsResponse; choices: PayChoice[] }) {
  const t = useTranslations("PayForPlan");
  const tStart = useTranslations("StartDate");
  const tStartErrors = useTranslations("StartDate.errors");
  const searchParams = useSearchParams();
  const range = useStartDateWindow();
  const [pickedPlan, setPickedPlan] = useState<number | null>(null);
  const [pickedChoice, setPickedChoice] = useState<PayChoice | null>(null);
  const [startDate, setStartDate] = useState(range.today);

  // ?plan=<id> (from the public plan cards) preselects a plan; one plan only is picked for them.
  const fromUrl = Number(searchParams.get("plan"));
  const urlPlan = options.plans.find((p) => p.id === fromUrl)?.id ?? null;
  const planId = pickedPlan ?? urlPlan ?? (options.plans.length === 1 ? options.plans[0].id : null);
  const plan = options.plans.find((p) => p.id === planId) ?? null;
  const choice = pickedChoice && choices.includes(pickedChoice) ? pickedChoice : choices[0];

  const problem = startDateProblem(startDate, range);
  const startError = problem
    ? problem === "tooLate"
      ? tStartErrors("tooLate", { count: range.maxDays })
      : tStartErrors(problem)
    : undefined;
  const start: PickedStart = {
    value: startDate,
    valid: problem === null,
    forApi: startDateForApi(startDate, range.today),
  };

  return (
    <div className="space-y-6">
      <PlanStep plans={options.plans} selectedId={planId} onSelect={setPickedPlan} />

      <Card className={cn(!plan && "opacity-60")}>
        <CardHeader>
          <CardTitle className="text-lg">{t("method.stepTitle")}</CardTitle>
          <CardDescription>
            {plan ? t("method.stepHint") : t("method.pickPlanFirst")}
          </CardDescription>
        </CardHeader>
        {plan && (
          <CardContent className="space-y-6">
            <FormField
              id="pay-start"
              label={tStart("label")}
              error={startError}
              description={tStart("memberHint")}
            >
              <StartDatePicker
                id="pay-start"
                value={startDate}
                onChange={setStartDate}
                range={range}
                durationDays={plan.durationDays}
                error={startError}
              />
            </FormField>
            <MethodPicker choices={choices} selected={choice} onSelect={setPickedChoice} />
            {choice === "Online" ? (
              <OnlinePanel plan={plan} start={start} />
            ) : (
              <ManualPanel
                // A fresh form per plan and method, so a half-typed reference never goes to the wrong one.
                key={`${plan.id}-${choice}`}
                options={options}
                plan={plan}
                method={choice}
                start={start}
              />
            )}
          </CardContent>
        )}
      </Card>
    </div>
  );
}

/** The start date picked on the page: the raw value, whether it is allowed, and what the API gets. */
type PickedStart = { value: string; valid: boolean; forApi: string | null };

// ---------- Step 1: the plan ----------

function PlanStep({
  plans,
  selectedId,
  onSelect,
}: {
  plans: PayablePlan[];
  selectedId: number | null;
  onSelect: (id: number) => void;
}) {
  const t = useTranslations("PayForPlan.plans");
  const f = useFormat();
  const labelId = useId();

  return (
    <Card>
      <CardHeader>
        <CardTitle id={labelId} className="text-lg">
          {t("stepTitle")}
        </CardTitle>
        <CardDescription>{t("stepHint")}</CardDescription>
      </CardHeader>
      <CardContent>
        <div
          role="radiogroup"
          aria-labelledby={labelId}
          className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3"
        >
          {plans.map((plan) => {
            const selected = plan.id === selectedId;
            return (
              <button
                key={plan.id}
                type="button"
                role="radio"
                aria-checked={selected}
                onClick={() => onSelect(plan.id)}
                className={cn(
                  "flex flex-col items-start gap-1 rounded-xl border bg-card p-4 text-start transition-all hover:border-primary/50 hover:shadow-sm focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none",
                  selected && "border-primary shadow-sm ring-2 ring-primary",
                )}
              >
                <span className="flex w-full items-start justify-between gap-2">
                  <span className="font-semibold">
                    <LocalizedText en={plan.name} ar={plan.nameAr} />
                  </span>
                  {selected ? (
                    <CheckCircle2 className="size-5 shrink-0 text-primary" aria-hidden />
                  ) : (
                    <CircleDot className="size-5 shrink-0 text-muted-foreground/40" aria-hidden />
                  )}
                </span>
                <span className="text-2xl font-extrabold tabular-nums">{f.money(plan.price)}</span>
                <span className="text-sm text-muted-foreground">
                  {f.duration(plan.durationDays)}
                </span>
              </button>
            );
          })}
        </div>
      </CardContent>
    </Card>
  );
}

// ---------- Step 2: how to pay ----------

function MethodPicker({
  choices,
  selected,
  onSelect,
}: {
  choices: PayChoice[];
  selected: PayChoice;
  onSelect: (choice: PayChoice) => void;
}) {
  const t = useTranslations("PayForPlan.method");
  const labels = usePaymentLabels();

  return (
    <div
      role="radiogroup"
      aria-label={t("stepTitle")}
      className="grid gap-2 sm:grid-cols-2 lg:grid-cols-4"
    >
      {choices.map((choice) => {
        const Icon = choice === "Online" ? CreditCard : PAYMENT_METHOD_ICON[choice];
        const active = choice === selected;
        return (
          <button
            key={choice}
            type="button"
            role="radio"
            aria-checked={active}
            onClick={() => onSelect(choice)}
            className={cn(
              "flex items-center gap-2.5 rounded-lg border px-3 py-2.5 text-start text-sm font-medium transition-colors hover:bg-muted focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none",
              active && "border-primary bg-primary/10 text-primary hover:bg-primary/10",
            )}
          >
            <Icon className="size-4 shrink-0" aria-hidden />
            {choice === "Online" ? t("online") : labels.method(choice)}
          </button>
        );
      })}
    </div>
  );
}

/** One gym payment detail (address, number, bank account) with a Copy button. */
function DetailRow({
  label,
  value,
  multiline = false,
}: {
  label: string;
  value: string;
  multiline?: boolean;
}) {
  return (
    <div className="flex flex-wrap items-start justify-between gap-3 rounded-lg border bg-muted/40 p-3">
      <div className="min-w-0 space-y-0.5">
        <p className="text-xs text-muted-foreground">{label}</p>
        <p
          dir="auto"
          className={cn(
            "font-mono text-sm font-semibold break-all",
            multiline && "font-sans font-medium break-words whitespace-pre-line",
          )}
        >
          {value}
        </p>
      </div>
      <CopyButton value={value} label={label} />
    </div>
  );
}

/** The gym's details for the chosen manual method, in the page language (falling back to the other). */
function MethodDetails({
  options,
  method,
}: {
  options: PaymentOptionsResponse;
  method: ManualPaymentMethod;
}) {
  const t = useTranslations("PayForPlan.details");
  const locale = useLocale();

  if (method === "InstaPay") {
    return <DetailRow label={t("instaPay")} value={options.instaPayAddress?.trim() ?? ""} />;
  }
  if (method === "MobileWallet") {
    const numbers = (options.walletNumbers ?? "")
      .split(/\r?\n/)
      .map((n) => n.trim())
      .filter(Boolean);
    return (
      <div className="space-y-2">
        <p className="text-sm text-muted-foreground">{t("walletHint")}</p>
        {numbers.map((number, index) => (
          <DetailRow
            key={`${number}-${index}`}
            label={numbers.length > 1 ? t("walletN", { n: index + 1 }) : t("wallet")}
            value={number}
          />
        ))}
      </div>
    );
  }
  const bank = localized(locale, options.bankDetailsEn, options.bankDetailsAr) ?? "";
  return <DetailRow label={t("bank")} value={bank} multiline />;
}

function ManualPanel({
  options,
  plan,
  method,
  start,
}: {
  options: PaymentOptionsResponse;
  plan: PayablePlan;
  method: ManualPaymentMethod;
  start: PickedStart;
}) {
  const t = useTranslations("PayForPlan");
  const locale = useLocale();
  const f = useFormat();
  const notes = localized(locale, options.notesEn, options.notesAr);

  return (
    <div className="space-y-6">
      <ol className="grid gap-3 text-sm sm:grid-cols-3">
        {(["transfer", "reference", "proof"] as const).map((step, index) => (
          <li key={step} className="flex gap-3 rounded-lg bg-muted/50 p-3">
            <span className="flex size-6 shrink-0 items-center justify-center rounded-full bg-primary text-xs font-bold text-primary-foreground tabular-nums">
              {f.number(index + 1)}
            </span>
            <span>
              {step === "transfer"
                ? t.rich("steps.transfer", {
                    amount: f.money(plan.price),
                    b: (chunks) => (
                      <strong className="font-semibold text-foreground">{chunks}</strong>
                    ),
                  })
                : t(`steps.${step}`)}
            </span>
          </li>
        ))}
      </ol>

      <div className="space-y-3">
        <MethodDetails options={options} method={method} />
        <DetailRow label={t("details.amount")} value={String(plan.price)} />
        {notes && (
          <Alert>
            <Info />
            <AlertTitle>{t("details.notes")}</AlertTitle>
            <AlertDescription>
              <p dir="auto" className="whitespace-pre-line">
                {notes}
              </p>
            </AlertDescription>
          </Alert>
        )}
      </div>

      <ManualRequestForm plan={plan} method={method} start={start} />
    </div>
  );
}

type PickedProof = { file: File; url: string };

function ManualRequestForm({
  plan,
  method,
  start,
}: {
  plan: PayablePlan;
  method: ManualPaymentMethod;
  start: PickedStart;
}) {
  const t = useTranslations("PayForPlan");
  const tForm = useTranslations("PayForPlan.form");
  const f = useFormat();
  const router = useRouter();
  const queryClient = useQueryClient();
  const create = useCreateMyPaymentRequest();
  const proofId = useId();
  const [proof, setProof] = useState<PickedProof | null>(null);
  const [proofError, setProofError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<PaymentRequestValues>({
    resolver: zodResolver(paymentRequestSchema(tForm)),
    defaultValues: { reference: "", note: "" },
  });

  // The preview is an object URL: freed when another file is picked or the form goes away.
  useEffect(() => {
    return () => {
      if (proof) URL.revokeObjectURL(proof.url);
    };
  }, [proof]);

  const pickProof = (file: File | undefined) => {
    if (!file) return;
    const problem = proofProblem(file);
    if (problem) {
      setProofError(tForm(problem));
      return;
    }
    setProofError(null);
    setProof({ file, url: URL.createObjectURL(file) });
  };

  const onSubmit = async (values: PaymentRequestValues) => {
    // The picker above already shows what is wrong with the date.
    if (!start.valid) {
      document.getElementById("pay-start")?.focus();
      return;
    }
    try {
      const saved = await create.mutateAsync({
        planId: plan.id,
        method,
        reference: values.reference,
        note: values.note || null,
        proof: proof?.file ?? null,
        startDate: start.forApi,
      });
      toast.success(tForm("sent"), {
        description: saved.requestedStartDate
          ? tForm("sentBodyUpcoming", {
              date: f.plainDate(saved.startsOn ?? saved.requestedStartDate),
            })
          : tForm("sentBody"),
      });
      router.push("/me/payment-requests");
    } catch (error) {
      const known = memberErrorKey(error);
      if (known === "proofType" || known === "proofSize") {
        setProofError(t(`errors.${known}`));
        return;
      }
      if (known) {
        setError("root.server", { type: "server", message: t(`errors.${known}`) });
        // The plan, the methods or the open request changed: show the page as it is now.
        if (known !== "planNotFound") {
          void queryClient.invalidateQueries({ queryKey: myPaymentRequestKeys.options() });
        }
        return;
      }
      const proofField = error instanceof ApiError ? error.fieldErrors.proof : undefined;
      if (proofField?.length) setProofError(proofField[0]);
      applyServerErrors(error, setError, ["reference", "note"]);
    }
  };

  const size = (bytes: number) =>
    bytes < 1024 * 1024
      ? tForm("sizeKb", { value: f.number(Math.round(bytes / 1024)) })
      : tForm("sizeMb", { value: f.number(Math.round((bytes / (1024 * 1024)) * 10) / 10) });

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-5 border-t pt-6">
      <FormError message={errors.root?.server?.message} />

      <FormField
        id="pay-reference"
        label={tForm("reference")}
        error={errors.reference?.message}
        description={tForm("referenceHint")}
      >
        <Input
          {...fieldProps("pay-reference", errors.reference?.message, true)}
          maxLength={REFERENCE_MAX}
          dir="ltr"
          autoComplete="off"
          placeholder={tForm("referencePlaceholder")}
          className="font-mono"
          {...register("reference")}
        />
      </FormField>

      <FormField
        id="pay-note"
        label={tForm("note")}
        error={errors.note?.message}
        description={tForm("noteHint")}
      >
        <Textarea
          {...fieldProps("pay-note", errors.note?.message, true)}
          maxLength={NOTE_MAX}
          rows={3}
          dir="auto"
          {...register("note")}
        />
      </FormField>

      <FormField
        id={proofId}
        label={tForm("proof")}
        error={proofError ?? undefined}
        description={tForm("proofHint")}
      >
        {proof ? (
          <div className="flex items-start gap-3 rounded-lg border p-3">
            {/* A local object URL of the picked file, so next/image can't be used. */}
            {/* eslint-disable-next-line @next/next/no-img-element */}
            <img
              src={proof.url}
              alt={tForm("proofPreviewAlt")}
              className="size-20 shrink-0 rounded-md border object-cover"
            />
            <div className="min-w-0 flex-1 space-y-1 text-sm">
              <p className="truncate font-medium" dir="auto">
                {proof.file.name}
              </p>
              <p className="text-muted-foreground">{size(proof.file.size)}</p>
            </div>
            <Button
              type="button"
              variant="ghost"
              size="icon"
              onClick={() => setProof(null)}
              aria-label={tForm("proofRemove")}
              title={tForm("proofRemove")}
            >
              <X />
            </Button>
          </div>
        ) : (
          <label
            htmlFor={proofId}
            className="flex cursor-pointer items-center justify-center gap-2 rounded-lg border border-dashed p-4 text-sm text-muted-foreground transition-colors hover:border-primary/50 hover:bg-muted/40 has-focus-visible:ring-[3px] has-focus-visible:ring-ring/50"
          >
            <ImageUp className="size-5" aria-hidden />
            {tForm("proofPick")}
            <input
              id={proofId}
              type="file"
              accept={PROOF_TYPES.join(",")}
              className="sr-only"
              aria-invalid={proofError ? true : undefined}
              aria-describedby={proofError ? `${proofId}-error` : `${proofId}-description`}
              onChange={(event) => {
                pickProof(event.target.files?.[0]);
                event.target.value = "";
              }}
            />
          </label>
        )}
      </FormField>

      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:items-center sm:justify-between">
        <p className="text-xs text-muted-foreground">{t("form.reviewHint")}</p>
        <Button type="submit" disabled={create.isPending} className="sm:min-w-48">
          {create.isPending && <Loader2 className="animate-spin" />}
          {tForm("submit", { amount: f.money(plan.price) })}
        </Button>
      </div>
    </form>
  );
}

function OnlinePanel({ plan, start }: { plan: PayablePlan; start: PickedStart }) {
  const t = useTranslations("PayForPlan");
  const locale = useLocale();
  const f = useFormat();
  const queryClient = useQueryClient();
  const checkout = useStartOnlinePayment();
  const [redirecting, setRedirecting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const onPay = async () => {
    setError(null);
    if (!start.valid) {
      document.getElementById("pay-start")?.focus();
      return;
    }
    try {
      const result = await checkout.mutateAsync({
        planId: plan.id,
        startDate: start.forApi,
        lang: preferredLanguage(locale),
      });
      // The checkout page comes from our API; still only follow a real http(s) link.
      const url = safeHttpUrl(new URL(result.checkoutUrl, window.location.origin).href);
      if (!url) throw new Error("Invalid checkout URL");
      setRedirecting(true);
      window.location.assign(url);
    } catch (err) {
      const known = memberErrorKey(err);
      if (known) {
        setError(t(`errors.${known}`));
        void queryClient.invalidateQueries({ queryKey: myPaymentRequestKeys.options() });
      } else {
        toastError(t("online.error"), err);
      }
    }
  };

  const busy = checkout.isPending || redirecting;

  return (
    <div className="space-y-4 border-t pt-6">
      <div className="flex items-start gap-3">
        <span className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary">
          <CreditCard className="size-5" />
        </span>
        <div className="space-y-1">
          <p className="font-semibold">{t("online.title")}</p>
          <p className="text-sm text-muted-foreground">{t("online.body")}</p>
          {start.valid && start.forApi && (
            <p className="text-sm font-medium">
              {t("online.startsOn", { date: f.plainDate(start.forApi) })}
            </p>
          )}
        </div>
      </div>
      <FormError message={error ?? undefined} />
      <Button onClick={onPay} disabled={busy} size="lg" className="w-full sm:w-auto">
        {busy ? <Loader2 className="animate-spin" /> : <CreditCard />}
        {redirecting
          ? t("online.redirecting")
          : t("online.button", { amount: f.money(plan.price) })}
      </Button>
    </div>
  );
}

// ---------- An open request ----------

function OpenRequestCard({ request }: { request: PaymentRequestResponse }) {
  const t = useTranslations("PayForPlan.open");
  const tCommon = useTranslations("Common");
  const f = useFormat();
  const labels = usePaymentLabels();
  const cancel = useCancelMyPaymentRequest();
  const [confirmOpen, setConfirmOpen] = useState(false);
  const awaiting = request.status === "AwaitingPayment";

  const onCancel = async () => {
    try {
      await cancel.mutateAsync(request.id);
      toast.success(t("cancelled"));
    } catch (error) {
      toastError(t("cancelError"), error);
    } finally {
      setConfirmOpen(false);
    }
  };

  return (
    <Card className="border-warning/40">
      <CardHeader className="flex flex-row items-start justify-between gap-3">
        <div className="flex items-start gap-3">
          <span
            className={cn(
              "flex size-10 shrink-0 items-center justify-center rounded-full",
              awaiting ? "bg-info/10 text-info" : "bg-warning/10 text-warning",
            )}
          >
            {awaiting ? <Clock className="size-5" /> : <Hourglass className="size-5" />}
          </span>
          <div className="space-y-1">
            <CardTitle className="text-lg">{awaiting ? t("awaitingTitle") : t("title")}</CardTitle>
            <CardDescription>{awaiting ? t("awaitingBody") : t("body")}</CardDescription>
          </div>
        </div>
        <RequestStatusBadge status={request.status} />
      </CardHeader>
      <CardContent className="space-y-5">
        <dl className="grid gap-3 text-sm sm:grid-cols-2">
          <Detail label={t("plan")}>
            <LocalizedText en={request.planName} ar={request.planNameAr} />
          </Detail>
          <Detail label={t("amount")}>
            <span className="tabular-nums">{f.money(request.amount)}</span>
          </Detail>
          <Detail label={t("method")}>{labels.method(request.method as PaymentMethod)}</Detail>
          {request.reference && (
            <Detail label={t("reference")}>
              <span dir="ltr" className="font-mono">
                {request.reference}
              </span>
            </Detail>
          )}
          <Detail label={t("sentOn")}>{f.dateTime(request.createdAt)}</Detail>
          <Detail label={t("startsOn")}>
            <RequestStart request={request} audience="member" className="text-sm text-foreground" />
          </Detail>
        </dl>
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" asChild>
            <Link href="/me/payment-requests">
              {t("viewAll")} <ArrowRight className="rtl:rotate-180" />
            </Link>
          </Button>
          <Button variant="ghost" className="text-destructive" onClick={() => setConfirmOpen(true)}>
            <X /> {t("cancel")}
          </Button>
        </div>
      </CardContent>

      <ConfirmDialog
        open={confirmOpen}
        onOpenChange={setConfirmOpen}
        title={t("cancelConfirmTitle")}
        description={t("cancelConfirmBody")}
        confirmLabel={t("cancelConfirm")}
        cancelLabel={tCommon("close")}
        destructive
        pending={cancel.isPending}
        onConfirm={onCancel}
      />
    </Card>
  );
}

function Detail({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="space-y-0.5">
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="font-medium">{children}</dd>
    </div>
  );
}

function PaySkeleton() {
  return (
    <div className="space-y-6">
      <Card>
        <CardHeader>
          <Skeleton className="h-6 w-40" />
          <Skeleton className="h-4 w-64" />
        </CardHeader>
        <CardContent className="grid gap-3 sm:grid-cols-3">
          {Array.from({ length: 3 }, (_, i) => (
            <Skeleton key={i} className="h-28 w-full rounded-xl" />
          ))}
        </CardContent>
      </Card>
      <Skeleton className="h-48 w-full rounded-xl" />
    </div>
  );
}
