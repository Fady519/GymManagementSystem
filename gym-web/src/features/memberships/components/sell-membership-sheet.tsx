"use client";

import { useState } from "react";
import { Controller, useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { CalendarCheck } from "lucide-react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import { FormSheet } from "@/components/shared/form-sheet";
import { isolate } from "@/lib/bidi";
import {
  MemberPicker,
  PaymentMethodPicker,
  PlanPicker,
  type PickedMember,
} from "@/features/memberships/components/membership-pickers";
import { useCreateMembership } from "@/features/memberships/queries";
import {
  amountPaidForApi,
  sellSchema,
  REFERENCE_MAX,
  type SellValues,
} from "@/features/memberships/schemas";
import {
  AmountPaidField,
  amountPaidTooHigh,
} from "@/features/memberships/components/amount-paid-field";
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
import { useFormat } from "@/hooks/use-format";
import { useGymTime } from "@/hooks/use-gym-time";
import { applyServerErrors } from "@/lib/form-errors";
import { useLocalized } from "@/lib/localized";
import type { PlanResponse } from "@/types";

const FORM_ID = "sell-membership-form";
const FIELDS = [
  "memberId",
  "planId",
  "startDate",
  "amountPaid",
  "paymentMethod",
  "reference",
  "notes",
] as const;
const CODE_TO_FIELD = {
  "Membership.AmountPaidTooHigh": "amountPaid",
  "Membership.AlreadyHasMembership": "memberId",
  "Membership.MemberNotFound": "memberId",
  "Membership.PlanNotFound": "planId",
  "Membership.PlanInactive": "planId",
  ...Object.fromEntries(START_DATE_CODES.map((code) => [code, "startDate"])),
} as const;

/** What is paid now: the typed amount (when valid and not above the price), else the full price. */
function paidNow(text: string, price: number): number {
  const value = text.trim() === "" ? price : Number(text);
  return Number.isFinite(value) && value >= 0 && value <= price ? value : price;
}

type SellFormProps = {
  presetMember: PickedMember | null;
  create: ReturnType<typeof useCreateMembership>;
  onSaved: () => void;
};

function SellForm({ presetMember, create, onSaved }: SellFormProps) {
  const l = useLocalized();
  const t = useTranslations("Memberships.sell");
  const tForm = useTranslations("Memberships.form");
  const tErrors = useTranslations("Memberships.errors");
  const tEnums = useTranslations("Enums.PaymentMethod");
  const tStart = useTranslations("StartDate");
  const tStartErrors = useTranslations("StartDate.errors");
  const tPaid = useTranslations("Memberships.amountPaid");
  const f = useFormat();
  const gt = useGymTime();
  const range = useStartDateWindow();
  const [member, setMember] = useState<PickedMember | null>(presetMember);
  const [plan, setPlan] = useState<PlanResponse | null>(null);
  const {
    handleSubmit,
    setError,
    setValue,
    register,
    control,
    formState: { errors },
  } = useForm<SellValues>({
    resolver: zodResolver(sellSchema(tErrors, startDateSchema(tStartErrors, range))),
    defaultValues: {
      memberId: presetMember?.id ?? 0,
      planId: "",
      startDate: range.today,
      amountPaid: "",
      reference: "",
      notes: "",
    },
  });
  const paymentMethod = useWatch({ control, name: "paymentMethod" });
  const startDate = useWatch({ control, name: "startDate" });
  const amountPaidText = useWatch({ control, name: "amountPaid" }) ?? "";

  const onSubmit = async (values: SellValues) => {
    if (plan && amountPaidTooHigh(values.amountPaid, plan.price)) {
      setError("amountPaid", {
        message: tErrors("amountPaidTooHigh", { amount: f.money(plan.price) }),
      });
      return;
    }
    try {
      const saved = await create.mutateAsync({
        memberId: values.memberId,
        planId: Number(values.planId),
        paymentMethod: values.paymentMethod,
        reference: values.paymentMethod !== "Cash" ? values.reference || null : null,
        notes: values.notes || null,
        startDate: startDateForApi(values.startDate, range.today),
        amountPaid: amountPaidForApi(values.amountPaid),
      });
      const paid = saved.pricePaid - saved.amountDue;
      const dueNote =
        saved.amountDue > 0 ? ` ${tPaid("stillDue", { amount: f.money(saved.amountDue) })}` : "";
      const plan = isolate(l(saved.planName, saved.planNameAr));
      const method = tEnums(values.paymentMethod);
      if (saved.state === "Upcoming") {
        toast.success(t("doneUpcoming", { name: isolate(saved.memberName) }), {
          description:
            t("doneBodyUpcoming", {
              plan,
              start: f.date(saved.startDate),
              when: tStart("inDays", {
                count: daysBetween(range.today, gt.dayKey(saved.startDate)),
              }),
              end: f.date(saved.endDate),
              amount: f.money(paid),
              method,
            }) + dueNote,
        });
      } else {
        toast.success(t("done", { name: isolate(saved.memberName) }), {
          description:
            t("doneBody", {
              plan,
              end: f.date(saved.endDate),
              amount: f.money(paid),
              method,
            }) + dueNote,
        });
      }
      onSaved();
    } catch (error) {
      applyServerErrors(error, setError, FIELDS, { codes: CODE_TO_FIELD });
    }
  };

  // The preview follows the picked start (or today while the date box holds something invalid).
  const start = startDateProblem(startDate, range) === null ? startDate : range.today;
  const startsToday = start === range.today;
  const end = plan ? f.plainDate(endDateOf(start, plan.durationDays)) : "";
  const startText = f.plainDate(start);

  return (
    <form id={FORM_ID} onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-6">
      <FormError message={errors.root?.server?.message} />

      <FormField id="sell-member" label={tForm("member")} error={errors.memberId?.message}>
        <MemberPicker
          id="sell-member"
          value={member}
          invalid={Boolean(errors.memberId)}
          onChange={(picked) => {
            setMember(picked);
            setValue("memberId", picked?.id ?? 0, { shouldValidate: Boolean(errors.memberId) });
          }}
        />
      </FormField>

      <FormField id="sell-plan" label={tForm("plan")} error={errors.planId?.message}>
        <Controller
          control={control}
          name="planId"
          render={({ field }) => (
            <PlanPicker
              id="sell-plan"
              value={field.value}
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
        id="sell-start"
        label={tStart("label")}
        error={errors.startDate?.message}
        description={tStart("hint", { count: range.maxDays })}
      >
        <Controller
          control={control}
          name="startDate"
          render={({ field }) => (
            <StartDatePicker
              id="sell-start"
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
        id="sell-amount"
        price={plan?.price ?? null}
        value={amountPaidText}
        error={errors.amountPaid?.message}
        registration={register("amountPaid")}
      />

      <FormField id="sell-method" label={tForm("paidBy")} error={errors.paymentMethod?.message}>
        <Controller
          control={control}
          name="paymentMethod"
          render={({ field }) => (
            <PaymentMethodPicker
              id="sell-method"
              value={field.value}
              onChange={field.onChange}
              invalid={Boolean(errors.paymentMethod)}
            />
          )}
        />
      </FormField>

      {paymentMethod && paymentMethod !== "Cash" && (
        <FormField
          id="sell-reference"
          label={tForm("reference")}
          error={errors.reference?.message}
          description={tForm("referenceHint")}
        >
          <Input
            {...fieldProps("sell-reference", errors.reference?.message, true)}
            maxLength={REFERENCE_MAX}
            dir="auto"
            autoComplete="off"
            placeholder={tForm("referencePlaceholder")}
            {...register("reference")}
          />
        </FormField>
      )}

      <FormField id="sell-notes" label={tForm("notes")} error={errors.notes?.message}>
        <Textarea
          {...fieldProps("sell-notes", errors.notes?.message)}
          rows={2}
          maxLength={500}
          dir="auto"
          placeholder={t("notesPlaceholder")}
          {...register("notes")}
        />
      </FormField>

      {plan && (
        <div className="flex items-start gap-3 rounded-xl border bg-muted/40 p-4">
          <CalendarCheck className="mt-0.5 size-5 shrink-0 text-primary" />
          <div className="text-sm">
            <p className="font-semibold">
              {paymentMethod
                ? t("previewAmountBy", {
                    amount: f.money(paidNow(amountPaidText, plan.price)),
                    method: tEnums(paymentMethod),
                  })
                : f.money(paidNow(amountPaidText, plan.price))}
            </p>
            {paidNow(amountPaidText, plan.price) < plan.price && (
              <p className="font-medium text-amber-700 dark:text-amber-400">
                {tPaid("stillDue", {
                  amount: f.money(plan.price - paidNow(amountPaidText, plan.price)),
                })}
              </p>
            )}
            <p className="text-muted-foreground">
              {member
                ? startsToday
                  ? t("previewPeriodMember", { end, name: isolate(member.name) })
                  : t("previewPeriodMemberFrom", {
                      start: startText,
                      end,
                      name: isolate(member.name),
                    })
                : startsToday
                  ? t("previewPeriod", { end })
                  : t("previewPeriodFrom", { start: startText, end })}
            </p>
          </div>
        </div>
      )}
    </form>
  );
}

type SellMembershipSheetProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** Opened from a member's profile: the member is already chosen. */
  presetMember?: PickedMember | null;
};

/** Sell a plan to a member: starts today or on a picked day, and records the payment. */
export function SellMembershipSheet({
  open,
  onOpenChange,
  presetMember = null,
}: SellMembershipSheetProps) {
  const t = useTranslations("Memberships.sell");
  const create = useCreateMembership();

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
      <SellForm presetMember={presetMember} create={create} onSaved={() => onOpenChange(false)} />
    </FormSheet>
  );
}
