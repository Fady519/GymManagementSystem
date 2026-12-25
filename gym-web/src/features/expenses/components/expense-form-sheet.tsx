"use client";

import { useMemo } from "react";
import { Controller, useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { z } from "zod";
import { Input } from "@/components/ui/input";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import { FormError, FormField, fieldProps } from "@/components/shared/form-field";
import { FormSheet } from "@/components/shared/form-sheet";
import {
  EXPENSE_AMOUNT_MAX,
  EXPENSE_CATEGORIES,
  EXPENSE_DESCRIPTION_MAX,
  isExpenseCategory,
} from "@/features/expenses/expense-meta";
import { useSaveExpense } from "@/features/expenses/queries";
import { useFormat } from "@/hooks/use-format";
import { useGymTime } from "@/hooks/use-gym-time";
import { applyServerErrors } from "@/lib/form-errors";
import { isPlainDate } from "@/lib/gym-time";
import { validationRules } from "@/lib/validation";
import type { ExpenseCategory, ExpenseResponse } from "@/types";

const FORM_ID = "expense-form";
const FIELDS = ["category", "amount", "spentOn", "description"] as const;

/** The expense rules (same as SaveExpenseRequestValidator), with messages in the current language. */
function useExpenseSchema(today: string) {
  const t = useTranslations("Expenses.errors");
  const tValidation = useTranslations("Validation");
  const f = useFormat();
  return useMemo(() => {
    const rules = validationRules(tValidation);
    return z.object({
      // ": boolean" keeps the value a plain string in the form (no narrowing to ExpenseCategory).
      category: z.string().refine((v): boolean => isExpenseCategory(v), t("categoryRequired")),
      amount: rules.money(EXPENSE_AMOUNT_MAX, f.money(EXPENSE_AMOUNT_MAX)),
      spentOn: z
        .string()
        .refine(isPlainDate, t("dayRequired"))
        .refine((v) => v <= today, t("dayInFuture")),
      description: z
        .string()
        .trim()
        .max(EXPENSE_DESCRIPTION_MAX, t("descriptionMax", { max: EXPENSE_DESCRIPTION_MAX })),
    });
  }, [t, tValidation, f, today]);
}
type ExpenseValues = z.infer<ReturnType<typeof useExpenseSchema>>;

type ExpenseFormProps = {
  expense: ExpenseResponse | null;
  save: ReturnType<typeof useSaveExpense>;
  onSaved: () => void;
};

function ExpenseForm({ expense, save, onSaved }: ExpenseFormProps) {
  const t = useTranslations("Expenses.form");
  const tEnums = useTranslations("Enums");
  const f = useFormat();
  const today = useGymTime().today();
  const schema = useExpenseSchema(today);
  const {
    control,
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<ExpenseValues>({
    resolver: zodResolver(schema),
    defaultValues: {
      category: expense?.category ?? "",
      amount: expense ? String(expense.amount) : "",
      spentOn: expense?.spentOn ?? today,
      description: expense?.description ?? "",
    },
  });

  const onSubmit = async (values: ExpenseValues) => {
    try {
      const saved = await save.mutateAsync({
        id: expense?.id ?? null,
        body: {
          category: values.category as ExpenseCategory,
          amount: Number(values.amount),
          spentOn: values.spentOn,
          description: values.description || null,
        },
      });
      const details = {
        amount: f.money(saved.amount),
        category: tEnums(`ExpenseCategory.${saved.category}`),
      };
      toast.success(expense ? t("saved") : t("added"), {
        description: t("savedDescription", details),
      });
      onSaved();
    } catch (error) {
      applyServerErrors(error, setError, FIELDS);
    }
  };

  return (
    <form id={FORM_ID} onSubmit={handleSubmit(onSubmit)} noValidate className="grid gap-5">
      <FormError message={errors.root?.server?.message} />

      <FormField id="expense-category" label={t("category")} error={errors.category?.message}>
        <Controller
          control={control}
          name="category"
          render={({ field }) => (
            <Select value={field.value} onValueChange={field.onChange}>
              <SelectTrigger
                {...fieldProps("expense-category", errors.category?.message, true)}
                className="w-full"
                onBlur={field.onBlur}
              >
                <SelectValue placeholder={t("categoryPlaceholder")} />
              </SelectTrigger>
              <SelectContent>
                {EXPENSE_CATEGORIES.map(({ value, icon: Icon }) => (
                  <SelectItem key={value} value={value}>
                    <Icon className="text-muted-foreground" />
                    {tEnums(`ExpenseCategory.${value}`)}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          )}
        />
      </FormField>

      <div className="grid gap-5 sm:grid-cols-2">
        <FormField
          id="expense-amount"
          label={t("amount")}
          error={errors.amount?.message}
          description={t("amountHint")}
        >
          <Input
            {...fieldProps("expense-amount", errors.amount?.message, true)}
            inputMode="decimal"
            dir="ltr"
            placeholder="750"
            maxLength={10}
            autoFocus={Boolean(expense)}
            {...register("amount")}
          />
        </FormField>

        <FormField
          id="expense-day"
          label={t("day")}
          error={errors.spentOn?.message}
          description={t("dayHint")}
        >
          <Input
            {...fieldProps("expense-day", errors.spentOn?.message, true)}
            type="date"
            max={today}
            {...register("spentOn")}
          />
        </FormField>
      </div>

      <FormField
        id="expense-description"
        label={t("description")}
        error={errors.description?.message}
        description={t("descriptionHint")}
      >
        <Textarea
          {...fieldProps("expense-description", errors.description?.message)}
          placeholder={t("descriptionPlaceholder")}
          maxLength={EXPENSE_DESCRIPTION_MAX}
          rows={3}
          {...register("description")}
        />
      </FormField>
    </form>
  );
}

type ExpenseFormSheetProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** null = a new expense. */
  expense: ExpenseResponse | null;
};

/** The side panel for adding or fixing an expense. */
export function ExpenseFormSheet({ open, onOpenChange, expense }: ExpenseFormSheetProps) {
  const t = useTranslations("Expenses.form");
  const save = useSaveExpense();

  return (
    <FormSheet
      open={open}
      onOpenChange={onOpenChange}
      title={expense ? t("titleEdit") : t("titleNew")}
      description={expense ? t("descriptionEdit") : t("descriptionNew")}
      formId={FORM_ID}
      submitLabel={expense ? t("submitEdit") : t("submitNew")}
      submitting={save.isPending}
    >
      <ExpenseForm
        // A new form (fresh defaults) for every expense opened.
        key={expense?.id ?? "new"}
        expense={expense}
        save={save}
        onSaved={() => onOpenChange(false)}
      />
    </FormSheet>
  );
}
