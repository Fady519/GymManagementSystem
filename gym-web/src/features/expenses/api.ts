import { apiClient } from "@/lib/api-client";
import type {
  ExpenseCategory,
  ExpenseResponse,
  ExpenseResponsePagedResult,
  ExpenseSummaryResponse,
  SaveExpenseRequest,
} from "@/types";

/** The filters of the expenses page. from / to are gym-local days "YYYY-MM-DD" (both inclusive). */
export type ExpenseFilters = {
  from: string | null;
  to: string | null;
  category: ExpenseCategory | null;
};

export type ExpenseListQuery = ExpenseFilters & { page: number; pageSize: number };

/** GET /api/expenses: newest day first. The owner gets every expense; staff only the ones they entered. */
export async function getExpenses(query: ExpenseListQuery): Promise<ExpenseResponsePagedResult> {
  const response = await apiClient.get<ExpenseResponsePagedResult>("/api/expenses", {
    params: query,
  });
  return response.data;
}

/** GET /api/expenses/summary (gym owner only): the total and the total per category. */
export async function getExpenseSummary(filters: ExpenseFilters): Promise<ExpenseSummaryResponse> {
  const response = await apiClient.get<ExpenseSummaryResponse>("/api/expenses/summary", {
    params: filters,
  });
  return response.data;
}

/** POST /api/expenses: a repair, a bill... */
export async function createExpense(body: SaveExpenseRequest): Promise<ExpenseResponse> {
  const response = await apiClient.post<ExpenseResponse>("/api/expenses", body);
  return response.data;
}

/** PUT /api/expenses/{id}. Staff: only their own, on the day they entered it (403 Expense.EditNotAllowed). */
export async function updateExpense(
  id: number,
  body: SaveExpenseRequest,
): Promise<ExpenseResponse> {
  const response = await apiClient.put<ExpenseResponse>(`/api/expenses/${id}`, body);
  return response.data;
}

/** DELETE /api/expenses/{id}. Same rule as editing. */
export async function deleteExpense(id: number): Promise<void> {
  await apiClient.delete(`/api/expenses/${id}`);
}
