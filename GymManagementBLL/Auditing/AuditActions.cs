namespace GymManagementBLL.Auditing
{
    /// <summary>
    /// The audited actions (the "Action" column of the audit log). Stable strings: the website translates them
    /// (auditLog.actions.* in en/ar) and the SuperAdmin filters by them. Add new ones here and to <see cref="All"/>.
    /// </summary>
    public static class AuditActions
    {
        // Memberships (money and access)
        public const string MembershipCancelled = "Membership.Cancelled";
        public const string MembershipRefunded = "Membership.Refunded";
        public const string MembershipFrozen = "Membership.Frozen";
        public const string MembershipUnfrozen = "Membership.Unfrozen";
        public const string MembershipPaymentCollected = "Membership.PaymentCollected";

        // Plans (prices)
        public const string PlanCreated = "Plan.Created";
        public const string PlanUpdated = "Plan.Updated";
        public const string PlanPriceChanged = "Plan.PriceChanged";
        public const string PlanActivated = "Plan.Activated";
        public const string PlanDeactivated = "Plan.Deactivated";
        public const string PlanDeleted = "Plan.Deleted";

        // Gym settings (one action per settings section)
        public const string SettingsGymUpdated = "Settings.GymUpdated";
        public const string SettingsHoursUpdated = "Settings.HoursUpdated";
        public const string SettingsRulesUpdated = "Settings.RulesUpdated";
        public const string SettingsPaymentsUpdated = "Settings.PaymentsUpdated";
        public const string SettingsBrandingUpdated = "Settings.BrandingUpdated";

        // Accounts
        public const string UserCreated = "User.Created";
        public const string UserDisabled = "User.Disabled";
        public const string UserEnabled = "User.Enabled";
        public const string UserTemporaryPasswordSet = "User.TemporaryPasswordSet";

        // Online / transfer payment requests
        public const string PaymentRequestApproved = "PaymentRequest.Approved";
        public const string PaymentRequestRejected = "PaymentRequest.Rejected";

        // Deletes and cancellations
        public const string MemberDeleted = "Member.Deleted";
        public const string TrainerDeleted = "Trainer.Deleted";
        public const string SessionCancelled = "Session.Cancelled";

        // Expenses (money out)
        public const string ExpenseCreated = "Expense.Created";
        public const string ExpenseUpdated = "Expense.Updated";
        public const string ExpenseDeleted = "Expense.Deleted";

        public static readonly IReadOnlyList<string> All =
        [
            MembershipCancelled, MembershipRefunded, MembershipFrozen, MembershipUnfrozen, MembershipPaymentCollected,
            PlanCreated, PlanUpdated, PlanPriceChanged, PlanActivated, PlanDeactivated, PlanDeleted,
            SettingsGymUpdated, SettingsHoursUpdated, SettingsRulesUpdated, SettingsPaymentsUpdated, SettingsBrandingUpdated,
            UserCreated, UserDisabled, UserEnabled, UserTemporaryPasswordSet,
            PaymentRequestApproved, PaymentRequestRejected,
            MemberDeleted, TrainerDeleted, SessionCancelled,
            ExpenseCreated, ExpenseUpdated, ExpenseDeleted,
        ];
    }

    /// <summary>The "EntityType" values of the audit log.</summary>
    public static class AuditEntities
    {
        public const string Membership = "Membership";
        public const string Plan = "Plan";
        public const string GymSettings = "GymSettings";
        public const string User = "User";
        public const string PaymentRequest = "PaymentRequest";
        public const string Member = "Member";
        public const string Trainer = "Trainer";
        public const string Session = "Session";
        public const string Expense = "Expense";

        public static readonly IReadOnlyList<string> All = [Membership, Plan, GymSettings, User, PaymentRequest, Member, Trainer, Session, Expense];
    }
}
