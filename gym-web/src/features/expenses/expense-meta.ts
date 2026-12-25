import {
  Building,
  CircleEllipsis,
  Droplets,
  Dumbbell,
  SprayCan,
  Users,
  Wifi,
  Wrench,
  Zap,
  type LucideIcon,
} from "lucide-react";
import type { ExpenseCategory } from "@/types";

/**
 * Every expense category the API accepts, in display order, with its icon. The words come from
 * the "Enums" messages: t(`ExpenseCategory.${value}`).
 */
export const EXPENSE_CATEGORIES: { value: ExpenseCategory; icon: LucideIcon }[] = [
  { value: "Maintenance", icon: Wrench },
  { value: "Electricity", icon: Zap },
  { value: "Water", icon: Droplets },
  { value: "Internet", icon: Wifi },
  { value: "Rent", icon: Building },
  { value: "Salaries", icon: Users },
  { value: "Equipment", icon: Dumbbell },
  { value: "Cleaning", icon: SprayCan },
  { value: "Other", icon: CircleEllipsis },
];

export const EXPENSE_CATEGORY_ICON = Object.fromEntries(
  EXPENSE_CATEGORIES.map((c) => [c.value, c.icon]),
) as Record<ExpenseCategory, LucideIcon>;

export function isExpenseCategory(value: string): value is ExpenseCategory {
  return EXPENSE_CATEGORIES.some((c) => c.value === value);
}

// Same limits as ExpenseValidators.cs (ExpenseLimits).
export const EXPENSE_AMOUNT_MAX = 9_999_999;
export const EXPENSE_DESCRIPTION_MAX = 300;
