import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { dashboardKeys } from "@/features/dashboard/queries";
import {
  createExpense,
  deleteExpense,
  getExpenseSummary,
  getExpenses,
  updateExpense,
  type ExpenseFilters,
  type ExpenseListQuery,
} from "@/features/expenses/api";
import { reportKeys } from "@/features/reports/queries";
import type { SaveExpenseRequest } from "@/types";

export const expenseKeys = {
  all: ["expenses"] as const,
  list: (query: ExpenseListQuery) => [...expenseKeys.all, "list", query] as const,
  summary: (filters: ExpenseFilters) => [...expenseKeys.all, "summary", filters] as const,
};

export function useExpenses(query: ExpenseListQuery) {
  return useQuery({
    queryKey: expenseKeys.list(query),
    queryFn: () => getExpenses(query),
    placeholderData: keepPreviousData,
  });
}

/** The totals: the gym owner only (`enabled` is false for staff, the API would answer 403). */
export function useExpenseSummary(filters: ExpenseFilters, enabled: boolean) {
  return useQuery({
    queryKey: expenseKeys.summary(filters),
    queryFn: () => getExpenseSummary(filters),
    placeholderData: keepPreviousData,
    enabled,
  });
}

/** An expense changes the profit: refresh the expenses, the dashboard numbers and the reports. */
async function refreshMoney(queryClient: ReturnType<typeof useQueryClient>) {
  await Promise.all([
    queryClient.invalidateQueries({ queryKey: expenseKeys.all }),
    queryClient.invalidateQueries({ queryKey: dashboardKeys.all }),
    queryClient.invalidateQueries({ queryKey: reportKeys.all }),
  ]);
}

/** Add (id = null) or change an expense. */
export function useSaveExpense() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ id, body }: { id: number | null; body: SaveExpenseRequest }) =>
      id === null ? createExpense(body) : updateExpense(id, body),
    onSuccess: () => refreshMoney(queryClient),
  });
}

export function useDeleteExpense() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: number) => deleteExpense(id),
    onSuccess: () => refreshMoney(queryClient),
  });
}
