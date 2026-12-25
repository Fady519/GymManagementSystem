"use client";

import { useState } from "react";
import { Controller, useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { ArrowRight, Loader2, Snowflake } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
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
import { Skeleton } from "@/components/ui/skeleton";
import { Textarea } from "@/components/ui/textarea";
import { ConfirmDialog } from "@/components/shared/confirm-dialog";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import { isolate } from "@/lib/bidi";
import { useGymRules } from "@/features/gym/gym-context";
import {
  PaymentMethodPicker,
  PlanPicker,
} from "@/features/memberships/components/membership-pickers";
import {
  useCancelMembership,
  useCollectPayment,
  useFreezeMembership,
  useRenewMembership,
  useUnfreezeMembership,
} from "@/features/memberships/queries";
import {
  AmountPaidField,
  amountPaidTooHigh,
} from "@/features/memberships/components/amount-paid-field";
import {
  amountPaidForApi,
  cancelMembershipSchema,
  collectSchema,
  freezeAllowance,
  freezeMaxDays,
  freezeSchema,
  REFERENCE_MAX,
  renewSchema,
  type CancelMembershipValues,
  type CollectValues,
  type FreezeValues,
  type RenewValues,
} from "@/features/memberships/schemas";
import { useFormat } from "@/hooks/use-format";
import { useGymTime } from "@/hooks/use-gym-time";
import { usePlans } from "@/features/plans/queries";
import { StartDatePicker } from "@/features/memberships/components/start-date-picker";
import {
  START_DATE_CODES,
  daysBetween,
  endDateOf,
  startDateForApi,
  startDateProblem,
  startDateSchema,
  useStartDateWindow,
} from "@/features/memberships/start-date";
import { useRouter } from "@/i18n/navigation";
import { applyServerErrors } from "@/lib/form-errors";
import { firstName } from "@/lib/format";
import { toastError } from "@/lib/notify";
import { cn } from "@/lib/utils";
import { useLocalized } from "@/lib/localized";
import type { MembershipResponse, PaymentMethod, PlanResponse } from "@/types";

const DAY_MS = 24 * 60 * 60 * 1000;
const addDaysTo = (date: string | number, days: number) =>
  new Date(new Date(date).getTime() + days * DAY_MS);

type DialogProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  membership: MembershipResponse | null;
};

/** "Before → after" line used in the previews. */
function Change({ label, before, after }: { label: string; before: string; after: string }) {
  return (
    <div className="flex items-center justify-between gap-3 text-sm">
      <span className="text-muted-foreground">{label}</span>
      <span className="flex items-center gap-1.5 font-medium tabular-nums">
        <span className="text-muted-foreground line-through decoration-1">{before}</span>
        <ArrowRight className="size-3.5 text-muted-foreground rtl:rotate-180" />
        {after}
      </span>
    </div>
  );
}

// ---------- Renew ----------

/**
 * Waits for the plans list (cached, the picker uses it too) so the member's current plan can be
 * picked already: most renewals are the same plan again, and the reception only taps "Confirm".
 */
function RenewForm({ membership, onDone }: { membership: MembershipResponse; onDone: () => void }) {
  const plans = usePlans(true);
  if (plans.isPending) {
    return (
      <div className="grid gap-2">
        {Array.from({ length: 3 }, (_, i) => (
          <Skeleton key={i} className="h-16 w-full rounded-lg" />
        ))}
      </div>
    );
  }
  // Only a plan that is still on sale can be renewed; otherwise nothing is picked.
  const current = plans.data?.find((p) => p.id === membership.planId) ?? null;
  return <RenewFormFields membership={membership} onDone={onDone} initialPlan={current} />;
}

function RenewFormFields({
  membership,
  onDone,
  initialPlan,
}: {
  membership: MembershipResponse;
  onDone: () => void;
  initialPlan: PlanResponse | null;
}) {
  const l = useLocalized();
  const t = useTranslations("Memberships.renew");
  const tForm = useTranslations("Memberships.form");
  const tErrors = useTranslations("Memberships.errors");
  const tCommon = useTranslations("Common");
  const tStart = useTranslations("StartDate");
  const tStartErrors = useTranslations("StartDate.errors");
  const tPaid = useTranslations("Memberships.amountPaid");
  const f = useFormat();
  const gt = useGymTime();
  const range = useStartDateWindow();
  const renew = useRenewMembership();
  const [plan, setPlan] = useState<PlanResponse | null>(initialPlan);
  const {
    control,
    handleSubmit,
    register,
    setError,
    formState: { errors },
  } = useForm<RenewValues>({
    resolver: zodResolver(renewSchema(tErrors, startDateSchema(tStartErrors, range))),
    defaultValues: {
      planId: initialPlan ? String(initialPlan.id) : "",
      startDate: range.today,
      amountPaid: "",
      reference: "",
      notes: "",
    },
  });
  const paymentMethod = useWatch({ control, name: "paymentMethod" });
  const startDate = useWatch({ control, name: "startDate" });
  const amountPaidText = useWatch({ control, name: "amountPaid" }) ?? "";

  // One membership at a time: only an ended membership is renewed; the new one starts today or on
  // the picked day (up to MaxStartDelayDays ahead).
  const start = startDateProblem(startDate, range) === null ? startDate : range.today;

  const onSubmit = async (values: RenewValues) => {
    if (plan && amountPaidTooHigh(values.amountPaid, plan.price)) {
      setError("amountPaid", {
        message: tErrors("amountPaidTooHigh", { amount: f.money(plan.price) }),
      });
      return;
    }
    try {
      const saved = await renew.mutateAsync({
        id: membership.id,
        body: {
          planId: Number(values.planId),
          paymentMethod: values.paymentMethod,
          reference: values.paymentMethod !== "Cash" ? values.reference || null : null,
          notes: values.notes || null,
          startDate: startDateForApi(values.startDate, range.today),
          amountPaid: amountPaidForApi(values.amountPaid),
        },
      });
      const dueNote =
        saved.amountDue > 0 ? ` ${tPaid("stillDue", { amount: f.money(saved.amountDue) })}` : "";
      const texts = {
        name: isolate(saved.memberName),
        plan: isolate(l(saved.planName, saved.planNameAr)),
        start: f.date(saved.startDate),
        end: f.date(saved.endDate),
      };
      toast.success(t("done"), {
        description:
          (saved.state === "Upcoming"
            ? t("doneBodyUpcoming", {
                ...texts,
                when: tStart("inDays", {
                  count: daysBetween(range.today, gt.dayKey(saved.startDate)),
                }),
              })
            : t("doneBody", texts)) + dueNote,
      });
      onDone();
    } catch (error) {
      applyServerErrors(
        error,
        setError,
        ["planId", "startDate", "amountPaid", "paymentMethod", "reference", "notes"],
        {
          codes: {
            "Membership.AmountPaidTooHigh": "amountPaid",
            "Membership.PlanInactive": "planId",
            "Membership.PlanNotFound": "planId",
            ...Object.fromEntries(START_DATE_CODES.map((code) => [code, "startDate" as const])),
          },
        },
      );
    }
  };

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-5">
      <FormError message={errors.root?.server?.message} />
      <FormField id="renew-plan" label={tForm("plan")} error={errors.planId?.message}>
        <Controller
          control={control}
          name="planId"
          render={({ field }) => (
            <PlanPicker
              id="renew-plan"
              value={field.value}
              currentPlanId={membership.planId}
              invalid={Boolean(errors.planId)}
              onChange={(planId, picked) => {
                field.onChange(planId);
                setPlan(picked);
              }}
            />
          )}
        />
      </FormField>
      <FormField
        id="renew-start"
        label={tStart("label")}
        error={errors.startDate?.message}
        description={tStart("hint", { count: range.maxDays })}
      >
        <Controller
          control={control}
          name="startDate"
          render={({ field }) => (
            <StartDatePicker
              id="renew-start"
              value={field.value}
              onChange={field.onChange}
              range={range}
              durationDays={plan?.durationDays}
              error={errors.startDate?.message}
            />
          )}
        />
      </FormField>
      <AmountPaidField
        id="renew-amount"
        price={plan?.price ?? null}
        value={amountPaidText}
        error={errors.amountPaid?.message}
        registration={register("amountPaid")}
      />
      <FormField id="renew-method" label={tForm("paidBy")} error={errors.paymentMethod?.message}>
        <Controller
          control={control}
          name="paymentMethod"
          render={({ field }) => (
            <PaymentMethodPicker
              id="renew-method"
              value={field.value}
              onChange={field.onChange}
              invalid={Boolean(errors.paymentMethod)}
            />
          )}
        />
      </FormField>
      {paymentMethod && paymentMethod !== "Cash" && (
        <FormField
          id="renew-reference"
          label={tForm("reference")}
          error={errors.reference?.message}
          description={tForm("referenceHint")}
        >
          <Input
            {...fieldProps("renew-reference", errors.reference?.message, true)}
            maxLength={REFERENCE_MAX}
            dir="auto"
            autoComplete="off"
            placeholder={tForm("referencePlaceholder")}
            {...register("reference")}
          />
        </FormField>
      )}
      <FormField id="renew-notes" label={tForm("notes")} error={errors.notes?.message}>
        <Input
          {...fieldProps("renew-notes", errors.notes?.message)}
          maxLength={500}
          dir="auto"
          {...register("notes")}
        />
      </FormField>
      {plan && (
        <p className="rounded-lg bg-muted/60 p-3 text-sm">
          <span className="font-semibold">{f.money(plan.price)}</span> ·{" "}
          {t(start === range.today ? "previewToday" : "previewRange", {
            start: f.plainDate(start),
            end: f.plainDate(endDateOf(start, plan.durationDays)),
          })}
        </p>
      )}
      <DialogFooter>
        <Button type="button" variant="outline" onClick={onDone} disabled={renew.isPending}>
          {tCommon("close")}
        </Button>
        <Button type="submit" disabled={renew.isPending}>
          {renew.isPending && <Loader2 className="animate-spin" />}
          {t("confirm")}
        </Button>
      </DialogFooter>
    </form>
  );
}

export function RenewMembershipDialog({ open, onOpenChange, membership }: DialogProps) {
  const l = useLocalized();
  const t = useTranslations("Memberships.renew");
  const f = useFormat();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-lg">
        {membership && (
          <>
            <DialogHeader>
              <DialogTitle>{t("title", { name: isolate(membership.memberName) })}</DialogTitle>
              <DialogDescription>
                {t("descriptionPick", {
                  plan: isolate(l(membership.planName, membership.planNameAr)),
                  end: f.date(membership.endDate),
                })}
              </DialogDescription>
            </DialogHeader>
            <RenewForm membership={membership} onDone={() => onOpenChange(false)} />
          </>
        )}
      </DialogContent>
    </Dialog>
  );
}

// ---------- Freeze ----------

function FreezeForm({
  membership,
  onDone,
}: {
  membership: MembershipResponse;
  onDone: () => void;
}) {
  const t = useTranslations("Memberships.freeze");
  const tForm = useTranslations("Memberships.form");
  const tErrors = useTranslations("Memberships.errors");
  const tEnums = useTranslations("Enums.MembershipState");
  const tCommon = useTranslations("Common");
  const f = useFormat();
  const freeze = useFreezeMembership();
  const [openedAt] = useState(() => Date.now());
  const rules = useGymRules();
  const allowance = freezeAllowance(membership.totalFrozenDays, rules);
  const maxDays = freezeMaxDays(membership.totalFrozenDays, rules);
  const {
    control,
    handleSubmit,
    register,
    setValue,
    setError,
    formState: { errors },
  } = useForm<FreezeValues>({
    resolver: zodResolver(freezeSchema(tErrors, rules, maxDays)),
    defaultValues: {
      days: String(Math.min(Math.max(7, rules.minFreezeDays), maxDays)),
      reason: "",
    },
  });
  const daysText = useWatch({ control, name: "days" });
  const days = Number(daysText);
  const validDays = Number.isInteger(days) && days >= rules.minFreezeDays && days <= maxDays;
  const quickPicks = [7, 14, 21, 30].filter((d) => d >= rules.minFreezeDays && d <= maxDays);

  const onSubmit = async (values: FreezeValues) => {
    try {
      const saved = await freeze.mutateAsync({
        id: membership.id,
        days: Number(values.days),
        reason: values.reason || null,
      });
      toast.success(t("done", { name: isolate(saved.memberName) }), {
        description: t("doneBody", {
          until: f.date(saved.frozenUntil!),
          end: f.date(saved.endDate),
        }),
      });
      onDone();
    } catch (error) {
      applyServerErrors(error, setError, ["days", "reason"], {
        codes: { "Membership.FreezeLimitReached": "days" },
      });
    }
  };

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-5">
      <FormError message={errors.root?.server?.message} />
      <FormField
        id="freeze-days"
        label={t("days")}
        error={errors.days?.message}
        description={t("daysHint", {
          min: rules.minFreezeDays,
          max: maxDays,
          left: allowance,
          total: rules.maxTotalFreezeDays,
        })}
      >
        <div className="flex flex-wrap items-center gap-2">
          <Input
            {...fieldProps("freeze-days", errors.days?.message, true)}
            inputMode="numeric"
            maxLength={2}
            className="w-20"
            autoFocus
            {...register("days")}
          />
          {quickPicks.map((d) => (
            <button
              key={d}
              type="button"
              onClick={() => setValue("days", String(d), { shouldValidate: true })}
              className={cn(
                "rounded-full border px-3 py-1 text-xs transition-colors",
                days === d
                  ? "border-primary bg-primary/10 text-primary"
                  : "text-muted-foreground hover:bg-muted",
              )}
            >
              {f.days(d)}
            </button>
          ))}
        </div>
      </FormField>
      <FormField id="freeze-reason" label={tForm("reason")} error={errors.reason?.message}>
        <Input
          {...fieldProps("freeze-reason", errors.reason?.message)}
          maxLength={200}
          dir="auto"
          placeholder={t("reasonPlaceholder")}
          {...register("reason")}
        />
      </FormField>

      <div className="space-y-2 rounded-xl border bg-info/5 p-4">
        <Change label={t("status")} before={tEnums("Active")} after={tEnums("Frozen")} />
        <Change
          label={t("frozenUntil")}
          before="—"
          after={validDays ? f.date(addDaysTo(openedAt, days)) : "—"}
        />
        <Change
          label={t("endsOn")}
          before={f.date(membership.endDate)}
          after={validDays ? f.date(addDaysTo(membership.endDate, days)) : "—"}
        />
        <p className="pt-1 text-xs text-muted-foreground">{t("effects")}</p>
      </div>

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onDone} disabled={freeze.isPending}>
          {tCommon("close")}
        </Button>
        <Button type="submit" disabled={freeze.isPending}>
          {freeze.isPending ? <Loader2 className="animate-spin" /> : <Snowflake />}
          {t("confirm")}
        </Button>
      </DialogFooter>
    </form>
  );
}

export function FreezeMembershipDialog({ open, onOpenChange, membership }: DialogProps) {
  const t = useTranslations("Memberships.freeze");
  const tCommon = useTranslations("Common");
  const rules = useGymRules();
  const allowance = membership ? freezeAllowance(membership.totalFrozenDays, rules) : 0;
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-md">
        {membership && (
          <>
            <DialogHeader>
              <DialogTitle>{t("title", { name: isolate(membership.memberName) })}</DialogTitle>
              <DialogDescription>{t("description")}</DialogDescription>
            </DialogHeader>
            {allowance < rules.minFreezeDays ? (
              <>
                <p className="rounded-lg bg-muted p-3 text-sm">
                  {t("limitReached", {
                    used: membership.totalFrozenDays,
                    total: rules.maxTotalFreezeDays,
                  })}
                </p>
                <DialogFooter>
                  <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
                    {tCommon("close")}
                  </Button>
                </DialogFooter>
              </>
            ) : (
              <FreezeForm membership={membership} onDone={() => onOpenChange(false)} />
            )}
          </>
        )}
      </DialogContent>
    </Dialog>
  );
}

// ---------- Unfreeze ----------

export function UnfreezeMembershipDialog(props: DialogProps) {
  // A new key each time it opens remounts the inner dialog, so it reads the clock again.
  return <UnfreezeConfirm key={`${props.membership?.id ?? 0}-${props.open}`} {...props} />;
}

function UnfreezeConfirm({ open, onOpenChange, membership }: DialogProps) {
  const t = useTranslations("Memberships.unfreeze");
  const f = useFormat();
  const unfreeze = useUnfreezeMembership();
  const [now] = useState(() => Date.now());
  // A started day counts as used, so only whole days left are given back (same rule as the API).
  const unused = membership?.frozenUntil
    ? Math.max(0, Math.floor((new Date(membership.frozenUntil).getTime() - now) / DAY_MS))
    : 0;

  return (
    <ConfirmDialog
      open={open}
      onOpenChange={onOpenChange}
      title={membership ? t("title", { name: isolate(membership.memberName) }) : t("confirm")}
      description={
        membership ? (
          <span className="block space-y-2">
            <span className="block">
              {t("body", { name: isolate(firstName(membership.memberName)) })}
            </span>
            <span className="block">
              {unused > 0
                ? t("daysBack", {
                    count: unused,
                    end: f.date(addDaysTo(membership.endDate, -unused)),
                    oldEnd: f.date(membership.endDate),
                  })
                : t("noDaysBack")}
            </span>
          </span>
        ) : (
          ""
        )
      }
      confirmLabel={t("confirm")}
      // "Cancel" next to "Unfreeze" reads badly in Arabic (both start with "إلغاء").
      cancelLabel={t("keep")}
      pending={unfreeze.isPending}
      onConfirm={() => {
        if (!membership) return;
        unfreeze.mutate(membership.id, {
          onSuccess: (saved) =>
            toast.success(t("done", { name: isolate(saved.memberName) }), {
              description: t("doneBody", { end: f.date(saved.endDate) }),
            }),
          onError: (error) => toastError(t("error"), error),
          onSettled: () => onOpenChange(false),
        });
      }}
    />
  );
}

// ---------- Cancel ----------

function CancelForm({
  membership,
  onDone,
}: {
  membership: MembershipResponse;
  onDone: () => void;
}) {
  const t = useTranslations("Memberships.cancel");
  const tForm = useTranslations("Memberships.form");
  const tErrors = useTranslations("Memberships.errors");
  const tEnums = useTranslations("Enums.PaymentMethod");
  const f = useFormat();
  const cancel = useCancelMembership();
  // Only what was paid can be given back: the price minus what is still due.
  const paid = membership.pricePaid - membership.amountDue;
  const {
    control,
    handleSubmit,
    register,
    setError,
    setValue,
    formState: { errors },
  } = useForm<CancelMembershipValues>({
    resolver: zodResolver(cancelMembershipSchema(tErrors, paid, f.money(paid))),
    defaultValues: { refundAmount: "", refundMethod: "", refundReference: "", reason: "" },
  });
  const refundText = useWatch({ control, name: "refundAmount" });
  const refund = Number(refundText) || 0;
  const refundMethod = useWatch({ control, name: "refundMethod" });

  const onSubmit = async (values: CancelMembershipValues) => {
    const amount = Number(values.refundAmount) || 0;
    try {
      const saved = await cancel.mutateAsync({
        id: membership.id,
        body: {
          refundAmount: amount > 0 ? amount : null,
          refundMethod: amount > 0 ? (values.refundMethod as PaymentMethod) : null,
          refundReference:
            amount > 0 && values.refundMethod !== "Cash" ? values.refundReference || null : null,
          reason: values.reason || null,
        },
      });
      toast.success(t("done", { name: isolate(saved.memberName) }), {
        description:
          amount > 0
            ? t("doneRefund", {
                amount: f.money(amount),
                method: tEnums(values.refundMethod as PaymentMethod),
              })
            : t("doneNoRefund"),
      });
      onDone();
    } catch (error) {
      applyServerErrors(
        error,
        setError,
        ["refundAmount", "refundMethod", "refundReference", "reason"],
        { codes: { "Membership.RefundTooHigh": "refundAmount" } },
      );
    }
  };

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-5">
      <FormError message={errors.root?.server?.message} />
      <FormField
        id="cancel-refund"
        label={t("refund")}
        error={errors.refundAmount?.message}
        description={t("refundHint", { amount: f.money(paid) })}
      >
        <div className="flex flex-wrap items-center gap-2">
          <Input
            {...fieldProps("cancel-refund", errors.refundAmount?.message, true)}
            inputMode="decimal"
            placeholder="0"
            maxLength={9}
            className="w-32"
            {...register("refundAmount")}
          />
          <Button
            type="button"
            variant="ghost"
            size="sm"
            onClick={() => setValue("refundAmount", String(paid), { shouldValidate: true })}
          >
            {t("fullRefund")}
          </Button>
        </div>
      </FormField>
      {refund > 0 && (
        <FormField id="cancel-method" label={t("refundedBy")} error={errors.refundMethod?.message}>
          <Controller
            control={control}
            name="refundMethod"
            render={({ field }) => (
              <PaymentMethodPicker
                id="cancel-method"
                value={field.value as PaymentMethod | ""}
                onChange={field.onChange}
                invalid={Boolean(errors.refundMethod)}
              />
            )}
          />
        </FormField>
      )}
      {refund > 0 && refundMethod && refundMethod !== "Cash" && (
        <FormField
          id="cancel-reference"
          label={t("refundReference")}
          error={errors.refundReference?.message}
        >
          <Input
            {...fieldProps("cancel-reference", errors.refundReference?.message)}
            maxLength={REFERENCE_MAX}
            dir="auto"
            autoComplete="off"
            placeholder={tForm("referencePlaceholder")}
            {...register("refundReference")}
          />
        </FormField>
      )}
      <FormField
        id="cancel-membership-reason"
        label={tForm("reason")}
        error={errors.reason?.message}
      >
        <Textarea
          {...fieldProps("cancel-membership-reason", errors.reason?.message)}
          rows={2}
          maxLength={200}
          dir="auto"
          placeholder={t("reasonPlaceholder")}
          {...register("reason")}
        />
      </FormField>
      <p className="rounded-lg bg-destructive/5 p-3 text-xs text-muted-foreground">
        {t("warning")}
      </p>
      <DialogFooter>
        <Button type="button" variant="outline" onClick={onDone} disabled={cancel.isPending}>
          {t("keep")}
        </Button>
        <Button type="submit" variant="destructive" disabled={cancel.isPending}>
          {cancel.isPending && <Loader2 className="animate-spin" />}
          {refund > 0 ? t("confirmRefund", { amount: f.money(refund) }) : t("confirm")}
        </Button>
      </DialogFooter>
    </form>
  );
}

export function CancelMembershipDialog({ open, onOpenChange, membership }: DialogProps) {
  const l = useLocalized();
  const t = useTranslations("Memberships.cancel");
  const f = useFormat();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-md">
        {membership && (
          <>
            <DialogHeader>
              <DialogTitle>{t("title", { name: isolate(membership.memberName) })}</DialogTitle>
              <DialogDescription>
                {t("description", {
                  plan: isolate(l(membership.planName, membership.planNameAr)),
                  start: f.date(membership.startDate),
                  end: f.date(membership.endDate),
                })}
              </DialogDescription>
            </DialogHeader>
            <CancelForm membership={membership} onDone={() => onOpenChange(false)} />
          </>
        )}
      </DialogContent>
    </Dialog>
  );
}

// ---------- Collect an amount due ----------

function CollectForm({
  membership,
  onDone,
}: {
  membership: MembershipResponse;
  onDone: () => void;
}) {
  const t = useTranslations("Memberships.collect");
  const tForm = useTranslations("Memberships.form");
  const tErrors = useTranslations("Memberships.errors");
  const tEnums = useTranslations("Enums.PaymentMethod");
  const f = useFormat();
  const router = useRouter();
  const collect = useCollectPayment();
  const due = membership.amountDue;
  const {
    control,
    handleSubmit,
    register,
    setError,
    formState: { errors },
  } = useForm<CollectValues>({
    resolver: zodResolver(collectSchema(tErrors, due, f.money(due))),
    defaultValues: { amount: String(due), reference: "", notes: "" },
  });
  const paymentMethod = useWatch({ control, name: "paymentMethod" });
  const amount = Number(useWatch({ control, name: "amount" })) || 0;
  const left = amount > 0 && amount <= due ? due - amount : due;

  const onSubmit = async (values: CollectValues) => {
    try {
      const payment = await collect.mutateAsync({
        id: membership.id,
        body: {
          amount: Number(values.amount),
          paymentMethod: values.paymentMethod,
          reference: values.paymentMethod !== "Cash" ? values.reference || null : null,
          notes: values.notes || null,
        },
      });
      const stillDue = due - payment.amount;
      toast.success(
        t("done", { amount: f.money(payment.amount), method: tEnums(values.paymentMethod) }),
        {
          description:
            stillDue > 0 ? t("doneLeft", { amount: f.money(stillDue) }) : t("donePaidOff"),
          action: {
            label: t("receipt"),
            onClick: () => router.push(`/dashboard/payments/${payment.id}/receipt`),
          },
        },
      );
      onDone();
    } catch (error) {
      applyServerErrors(error, setError, ["amount", "paymentMethod", "reference", "notes"], {
        codes: { "Membership.CollectTooHigh": "amount", "Membership.NothingDue": "amount" },
      });
    }
  };

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-5">
      <FormError message={errors.root?.server?.message} />
      <FormField
        id="collect-amount"
        label={t("amount")}
        error={errors.amount?.message}
        description={left > 0 ? t("leftAfter", { amount: f.money(left) }) : t("paysOff")}
      >
        <Input
          {...fieldProps("collect-amount", errors.amount?.message, true)}
          inputMode="decimal"
          maxLength={9}
          className="w-40"
          autoComplete="off"
          {...register("amount")}
        />
      </FormField>
      <FormField id="collect-method" label={tForm("paidBy")} error={errors.paymentMethod?.message}>
        <Controller
          control={control}
          name="paymentMethod"
          render={({ field }) => (
            <PaymentMethodPicker
              id="collect-method"
              value={field.value}
              onChange={field.onChange}
              invalid={Boolean(errors.paymentMethod)}
            />
          )}
        />
      </FormField>
      {paymentMethod && paymentMethod !== "Cash" && (
        <FormField
          id="collect-reference"
          label={tForm("reference")}
          error={errors.reference?.message}
          description={tForm("referenceHint")}
        >
          <Input
            {...fieldProps("collect-reference", errors.reference?.message)}
            maxLength={REFERENCE_MAX}
            dir="auto"
            autoComplete="off"
            placeholder={tForm("referencePlaceholder")}
            {...register("reference")}
          />
        </FormField>
      )}
      <FormField id="collect-notes" label={tForm("notes")} error={errors.notes?.message}>
        <Input
          {...fieldProps("collect-notes", errors.notes?.message)}
          maxLength={500}
          dir="auto"
          {...register("notes")}
        />
      </FormField>
      <DialogFooter>
        <Button type="button" variant="outline" onClick={onDone} disabled={collect.isPending}>
          {t("close")}
        </Button>
        <Button type="submit" disabled={collect.isPending}>
          {collect.isPending && <Loader2 className="animate-spin" />}
          {amount > 0 ? t("confirm", { amount: f.money(amount) }) : t("confirmEmpty")}
        </Button>
      </DialogFooter>
    </form>
  );
}

/** Money received for a membership that was sold with an amount still due (all of it or a part). */
export function CollectPaymentDialog({ open, onOpenChange, membership }: DialogProps) {
  const l = useLocalized();
  const t = useTranslations("Memberships.collect");
  const f = useFormat();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-md">
        {membership && (
          <>
            <DialogHeader>
              <DialogTitle>{t("title", { name: isolate(membership.memberName) })}</DialogTitle>
              <DialogDescription>
                {t("description", {
                  plan: isolate(l(membership.planName, membership.planNameAr)),
                  price: f.money(membership.pricePaid),
                  due: f.money(membership.amountDue),
                })}
              </DialogDescription>
            </DialogHeader>
            <CollectForm membership={membership} onDone={() => onOpenChange(false)} />
          </>
        )}
      </DialogContent>
    </Dialog>
  );
}
