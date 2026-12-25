import type { components } from "@/types/api";

/**
 * Friendly names for the types generated from docs/openapi.json (run `npm run gen:api` after the API changes).
 * Add a line here when a page needs a new type.
 */
type Schemas = components["schemas"];

export type PlanResponse = Schemas["PlanResponse"];
export type CategoryResponse = Schemas["CategoryResponse"];
export type SessionResponse = Schemas["SessionResponse"];
export type SessionResponsePagedResult = Schemas["SessionResponsePagedResult"];

// Auth
export type AuthResponse = Schemas["AuthResponse"];
export type CurrentUserResponse = Schemas["CurrentUserResponse"];
export type LoginRequest = Schemas["LoginRequest"];
export type RegisterRequest = Schemas["RegisterRequest"];
export type ForgotPasswordRequest = Schemas["ForgotPasswordRequest"];
export type ResetPasswordRequest = Schemas["ResetPasswordRequest"];
export type AcceptInviteRequest = Schemas["AcceptInviteRequest"];
export type ChangePasswordRequest = Schemas["ChangePasswordRequest"];
export type MessageResponse = Schemas["MessageResponse"];
export type Gender = Schemas["Gender"];

// Dashboards
export type AnalyticsSummaryResponse = Schemas["AnalyticsSummaryResponse"];
export type MembershipResponse = Schemas["MembershipResponse"];
export type MembershipResponsePagedResult = Schemas["MembershipResponsePagedResult"];
export type MembershipState = Schemas["MembershipState"];

/**
 * The generator drops "| null" on properties that point to another schema (address, healthRecord),
 * even though the API sends null when they are empty. This puts it back so TypeScript makes us check.
 */
type WithNullable<T, K extends keyof T> = Omit<T, K> & { [P in K]: T[P] | null };

// Shared parts
export type AddressDto = Schemas["AddressDto"];
export type HealthRecordDto = Schemas["HealthRecordDto"];

// Members
export type MemberResponse = WithNullable<Schemas["MemberResponse"], "address" | "healthRecord">;
export type MemberListItem = Schemas["MemberListItem"];
export type MemberListItemPagedResult = Schemas["MemberListItemPagedResult"];
export type MemberMembershipState = Schemas["MemberMembershipState"];
export type MemberSortBy = Schemas["MemberSortBy"];
export type CreateMemberRequest = WithNullable<
  Schemas["CreateMemberRequest"],
  "address" | "healthRecord"
>;
export type UpdateMemberRequest = WithNullable<Schemas["UpdateMemberRequest"], "address">;
/** inviteLink: the one-time "set your password" link, only when the invite email could NOT be sent. */
export type MemberWithAccountResponse = {
  member: MemberResponse;
  inviteSent: boolean;
  inviteLink: string | null;
};

// Trainers
export type TrainerResponse = WithNullable<Schemas["TrainerResponse"], "address">;
export type TrainerResponsePagedResult = Omit<Schemas["TrainerResponsePagedResult"], "items"> & {
  items: TrainerResponse[];
};
export type SaveTrainerRequest = WithNullable<Schemas["SaveTrainerRequest"], "address">;
/** inviteLink: the one-time "set your password" link, only when the invite email could NOT be sent. */
export type TrainerWithAccountResponse = {
  trainer: TrainerResponse;
  inviteSent: boolean;
  inviteLink: string | null;
};

// Plans and categories
export type CreatePlanRequest = Schemas["CreatePlanRequest"];
export type UpdatePlanRequest = Schemas["UpdatePlanRequest"];
export type PlanFeatureDto = Schemas["PlanFeatureDto"];
export type SaveCategoryRequest = Schemas["SaveCategoryRequest"];

// Payments
export type PaymentResponse = Schemas["PaymentResponse"];
export type CollectPaymentRequest = Schemas["CollectPaymentRequest"];
export type PaymentResponsePagedResult = Schemas["PaymentResponsePagedResult"];
export type PaymentSummaryResponse = Schemas["PaymentSummaryResponse"];
export type PaymentMethod = Schemas["PaymentMethod"];
export type PaymentType = Schemas["PaymentType"];

// Expenses (money out; totals for the owner only)
export type ExpenseCategory = Schemas["ExpenseCategory"];
export type ExpenseResponse = Schemas["ExpenseResponse"];
export type ExpenseResponsePagedResult = Schemas["ExpenseResponsePagedResult"];
export type ExpenseSummaryResponse = Schemas["ExpenseSummaryResponse"];
export type ExpenseCategoryTotal = Schemas["ExpenseCategoryTotal"];
export type SaveExpenseRequest = Schemas["SaveExpenseRequest"];

// Sessions and bookings
export type SessionState = Schemas["SessionState"];
export type SaveSessionRequest = Schemas["SaveSessionRequest"];
export type SessionBookingItem = Schemas["SessionBookingItem"];
export type AvailableMemberItem = Schemas["AvailableMemberItem"];
export type BookingResponse = Schemas["BookingResponse"];
export type BookingStatus = Schemas["BookingStatus"];
export type MyBookingItem = Schemas["MyBookingItem"];
export type MyBookingItemPagedResult = Schemas["MyBookingItemPagedResult"];

// Memberships
export type MembershipDetailsResponse = Schemas["MembershipDetailsResponse"];
export type MembershipFreezeResponse = Schemas["MembershipFreezeResponse"];
export type CreateMembershipRequest = Schemas["CreateMembershipRequest"];
export type RenewMembershipRequest = Schemas["RenewMembershipRequest"];
export type CancelMembershipRequest = WithNullable<
  Schemas["CancelMembershipRequest"],
  "refundMethod"
>;
export type FreezeMembershipRequest = Schemas["FreezeMembershipRequest"];

// Analytics (dashboard charts)
export type RevenuePeriod = Schemas["RevenuePeriod"];
export type RevenuePoint = Schemas["RevenuePoint"];
export type RevenueResponse = Schemas["RevenueResponse"];
export type MembersGrowthPoint = Schemas["MembersGrowthPoint"];
export type AttendanceRateResponse = Schemas["AttendanceRateResponse"];
export type PlanDistributionItem = Schemas["PlanDistributionItem"];
export type TopCategoryItem = Schemas["TopCategoryItem"];

// Check-ins (denyReason is null when the member was let in)
export type CheckInResult = Schemas["CheckInResult"];
export type CheckInDenyReason = Schemas["CheckInDenyReason"];
export type CheckInRequest = Schemas["CheckInRequest"];
export type CheckInResultResponse = WithNullable<Schemas["CheckInResultResponse"], "denyReason">;
export type CheckInResponse = WithNullable<Schemas["CheckInResponse"], "denyReason">;
export type CheckInResponsePagedResult = Omit<Schemas["CheckInResponsePagedResult"], "items"> & {
  items: CheckInResponse[];
};

// Visits (a member's check-ins) and the admin reports page
export type VisitItem = WithNullable<Schemas["VisitItem"], "denyReason">;
export type VisitsResponse = Omit<Schemas["VisitsResponse"], "items"> & {
  items: Omit<Schemas["VisitItemPagedResult"], "items"> & { items: VisitItem[] };
};
export type ReportResponse = Schemas["ReportResponse"];
export type RevenueByDay = Schemas["RevenueByDay"];
export type RevenueByPlan = Schemas["RevenueByPlan"];
export type RevenueByMethod = Schemas["RevenueByMethod"];
export type ExpenseByCategory = Schemas["ExpenseByCategory"];
export type TrainerReportRow = Schemas["TrainerReportRow"];

// Exports
export type ExportFormat = Schemas["ExportFormat"];

// Gym settings and the public website (no login needed)
export type GymSettingsResponse = Schemas["GymSettingsResponse"];
export type UpdateGymSettingsRequest = Schemas["UpdateGymSettingsRequest"];
export type BusinessRulesDto = Schemas["BusinessRulesDto"];
export type OpeningHoursDto = Schemas["OpeningHoursDto"];
export type SpecialHoursDto = Schemas["SpecialHoursDto"];
export type UpdateOpeningHoursRequest = Schemas["UpdateOpeningHoursRequest"];
export type DayOfWeek = Schemas["DayOfWeek"];
export type PublicStatsResponse = Schemas["PublicStatsResponse"];
export type PublicTrainerResponse = Schemas["PublicTrainerResponse"];

// Member portal
export type CheckInCodeResponse = Schemas["CheckInCodeResponse"];
export type UpdateMyProfileRequest = WithNullable<Schemas["UpdateMyProfileRequest"], "address">;

// Printable documents: membership card and payment receipts
export type GymHeaderDto = Schemas["GymHeaderDto"];
export type MembershipCardResponse = Schemas["MembershipCardResponse"];
export type ReceiptResponse = Schemas["ReceiptResponse"];

// Login accounts (Super admin only)
export type UserResponse = Schemas["UserResponse"];
export type UserResponsePagedResult = Schemas["UserResponsePagedResult"];
export type CreateAdminRequest = Schemas["CreateAdminRequest"];
export type CreatedUserResponse = Schemas["CreatedUserResponse"];
export type InviteResponse = Schemas["InviteResponse"];
export type TemporaryPasswordRequest = Schemas["TemporaryPasswordRequest"];

// Audit log (Super admin only)
export type AuditLogResponse = Schemas["AuditLogResponse"];
export type AuditLogResponsePagedResult = Schemas["AuditLogResponsePagedResult"];
export type AuditLogFiltersResponse = Schemas["AuditLogFiltersResponse"];
export type AuditChange = Schemas["AuditChange"];

// My account (every role)
export type AccountProfileResponse = Schemas["AccountProfileResponse"];
export type UpdateAccountProfileRequest = Schemas["UpdateAccountProfileRequest"];
