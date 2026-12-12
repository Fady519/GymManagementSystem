using FluentValidation;
using GymManagementBLL.Abstractions;
using GymManagementBLL.DTOs.Auth;
using GymManagementBLL.DTOs.Users;
using GymManagementBLL.Validators.Common;

namespace GymManagementBLL.Validators.Auth
{
    public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
    {
        public RegisterRequestValidator(IClock clock)
        {
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.Name).PersonName();
            RuleFor(x => x.Email).ValidEmail();
            RuleFor(x => x.Phone).EgyptianPhone();
            RuleFor(x => x.Password).StrongPassword();
            RuleFor(x => x.DateOfBirth).Age(DateOnly.FromDateTime(clock.UtcNow), minAge: 12);
            RuleFor(x => x.Gender).IsInEnum();
            RuleFor(x => x.PreferredLanguage).MaximumLength(10);
        }
    }

    public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
    {
        public LoginRequestValidator()
        {
            RuleFor(x => x.Email).NotEmpty();
            RuleFor(x => x.Password).NotEmpty();
            RuleFor(x => x.PreferredLanguage).MaximumLength(10);
        }
    }

    public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
    {
        public ChangePasswordRequestValidator()
        {
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.CurrentPassword).NotEmpty();
            RuleFor(x => x.NewPassword).StrongPassword()
                .NotEqual(x => x.CurrentPassword).WithMessage("The new password must be different from the current one.");
        }
    }

    public sealed class CreateAdminRequestValidator : AbstractValidator<CreateAdminRequest>
    {
        public CreateAdminRequestValidator()
        {
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.FullName).PersonName();
            RuleFor(x => x.Email).ValidEmail();
            RuleFor(x => x.TemporaryPassword!).StrongPassword()
                .When(x => !string.IsNullOrEmpty(x.TemporaryPassword));
        }
    }

    public sealed class UpdateAccountProfileRequestValidator : AbstractValidator<GymManagementBLL.DTOs.Account.UpdateAccountProfileRequest>
    {
        public UpdateAccountProfileRequestValidator()
        {
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.FullName).PersonName();
            RuleFor(x => x.BioEn!).Must(b => b.Trim().Length <= CommonRules.BioMax)
                .WithMessage($"The bio must be at most {CommonRules.BioMax} characters.")
                .When(x => !string.IsNullOrWhiteSpace(x.BioEn));
            RuleFor(x => x.BioAr!).Must(b => b.Trim().Length <= CommonRules.BioMax)
                .WithMessage($"The bio must be at most {CommonRules.BioMax} characters.")
                .When(x => !string.IsNullOrWhiteSpace(x.BioAr));
        }
    }

    public sealed class TemporaryPasswordRequestValidator : AbstractValidator<TemporaryPasswordRequest>
    {
        public TemporaryPasswordRequestValidator()
        {
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.Password).StrongPassword();
        }
    }

    public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
    {
        public ForgotPasswordRequestValidator()
        {
            RuleFor(x => x.Email).ValidEmail();
        }
    }

    public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
    {
        public ResetPasswordRequestValidator()
        {
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.Email).ValidEmail();
            RuleFor(x => x.Token).NotEmpty();
            RuleFor(x => x.NewPassword).StrongPassword();
        }
    }

    public sealed class AcceptInviteRequestValidator : AbstractValidator<AcceptInviteRequest>
    {
        public AcceptInviteRequestValidator()
        {
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.Email).ValidEmail();
            RuleFor(x => x.Token).NotEmpty();
            RuleFor(x => x.Password).StrongPassword();
        }
    }
}
