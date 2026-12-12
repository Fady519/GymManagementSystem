using FluentValidation;
using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Bookings;
using GymManagementBLL.DTOs.Sessions;

namespace GymManagementBLL.Validators.Sessions
{
    public sealed class SaveSessionRequestValidator : AbstractValidator<SaveSessionRequest>
    {
        public SaveSessionRequestValidator(IClock clock, IGymSettingsCache settings)
        {
            // The limits are gym settings stored in the database (cached in memory).
            var rules = settings.Get().Rules;
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.Description).NotEmpty().Length(2, 500);
            RuleFor(x => x.DescriptionAr).MaximumLength(500);

            // H7 fix: the old form accepted 0; the database needs at least 1.
            RuleFor(x => x.Capacity).InclusiveBetween(1, rules.MaxSessionCapacity);

            RuleFor(x => x.CategoryId).GreaterThan(0);
            RuleFor(x => x.TrainerId).GreaterThan(0);

            // UTC only, so "18:00" means the same thing on every server and browser.
            RuleFor(x => x.StartDate)
                .Must(d => d.Kind == DateTimeKind.Utc).WithMessage("Send the time in UTC, e.g. 2026-10-10T16:00:00Z.")
                .GreaterThan(_ => clock.UtcNow).WithMessage("The session must start in the future.");

            RuleFor(x => x.EndDate)
                .Must(d => d.Kind == DateTimeKind.Utc).WithMessage("Send the time in UTC, e.g. 2026-10-10T17:00:00Z.")
                .GreaterThan(x => x.StartDate).WithMessage("The session must end after it starts.");

            RuleFor(x => x)
                .Must(x => (x.EndDate - x.StartDate).TotalMinutes >= rules.MinSessionMinutes
                        && (x.EndDate - x.StartDate).TotalMinutes <= rules.MaxSessionMinutes)
                .OverridePropertyName("EndDate")
                .WithMessage($"A session lasts between {rules.MinSessionMinutes} and {rules.MaxSessionMinutes} minutes.")
                .When(x => x.EndDate > x.StartDate);
        }
    }

    public sealed class CancelSessionRequestValidator : AbstractValidator<CancelSessionRequest>
    {
        public CancelSessionRequestValidator()
        {
            // Stop at the first failure, so Must() never calls Trim() on a missing reason.
            RuleLevelCascadeMode = CascadeMode.Stop;

            // Required: every booked member receives it by email, so "cancelled" alone isn't enough.
            RuleFor(x => x.Reason).NotEmpty().WithMessage("Tell members why the session is cancelled.")
                .Must(r => r.Trim().Length is >= 3 and <= 200).WithMessage("The reason must be 3–200 characters.");
        }
    }

    public sealed class SessionQueryValidator : AbstractValidator<SessionQuery>
    {
        public SessionQueryValidator()
        {
            RuleFor(x => x.State).IsInEnum();
            RuleFor(x => x.To).GreaterThan(x => x.From).When(x => x.From is not null && x.To is not null);
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, PaginationExtensions.MaxPageSize);
        }
    }

    public sealed class CreateBookingRequestValidator : AbstractValidator<CreateBookingRequest>
    {
        public CreateBookingRequestValidator()
        {
            RuleFor(x => x.SessionId).GreaterThan(0);
            RuleFor(x => x.MemberId).GreaterThan(0).When(x => x.MemberId is not null);
        }
    }

    public sealed class BookSessionRequestValidator : AbstractValidator<BookSessionRequest>
    {
        public BookSessionRequestValidator()
        {
            RuleFor(x => x.SessionId).GreaterThan(0);
        }
    }

    public sealed class MyBookingsQueryValidator : AbstractValidator<MyBookingsQuery>
    {
        public MyBookingsQueryValidator()
        {
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, PaginationExtensions.MaxPageSize);
        }
    }
}
