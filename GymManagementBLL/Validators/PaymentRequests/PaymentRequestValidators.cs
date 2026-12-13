using FluentValidation;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.PaymentRequests;
using GymManagementDAL.Entities.Enums;

namespace GymManagementBLL.Validators.PaymentRequests
{
    public sealed class CreatePaymentRequestRequestValidator : AbstractValidator<CreatePaymentRequestRequest>
    {
        public CreatePaymentRequestRequestValidator()
        {
            RuleFor(x => x.PlanId).GreaterThan(0);

            RuleFor(x => x.Method)
                .Must(m => m is PaymentMethod.InstaPay or PaymentMethod.MobileWallet or PaymentMethod.BankTransfer)
                .WithMessage("Choose InstaPay, a mobile wallet or a bank transfer.");

            RuleFor(x => x.Reference)
                .NotEmpty().WithMessage("Type the transfer / transaction number from your app or SMS.")
                .MinimumLength(4).WithMessage("The transfer number is too short.")
                .MaximumLength(100);

            RuleFor(x => x.Note).MaximumLength(500);
        }
    }

    public sealed class StartOnlinePaymentRequestValidator : AbstractValidator<StartOnlinePaymentRequest>
    {
        public StartOnlinePaymentRequestValidator() => RuleFor(x => x.PlanId).GreaterThan(0);
    }

    public sealed class ApprovePaymentRequestRequestValidator : AbstractValidator<ApprovePaymentRequestRequest>
    {
        public ApprovePaymentRequestRequestValidator() => RuleFor(x => x.Note).MaximumLength(500);
    }

    public sealed class RejectPaymentRequestRequestValidator : AbstractValidator<RejectPaymentRequestRequest>
    {
        public RejectPaymentRequestRequestValidator()
        {
            RuleFor(x => x.Reason)
                .NotEmpty().WithMessage("Tell the member why, so they can fix it.")
                .MaximumLength(500);
        }
    }

    public sealed class PaymentRequestQueryValidator : AbstractValidator<PaymentRequestQuery>
    {
        public PaymentRequestQueryValidator()
        {
            RuleFor(x => x.Status).IsInEnum();
            RuleFor(x => x.Search).MaximumLength(50);
            RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
            RuleFor(x => x.PageSize).InclusiveBetween(1, PaginationExtensions.MaxPageSize);
        }
    }

    public sealed class FakeGatewayPaymentRequestValidator : AbstractValidator<FakeGatewayPaymentRequest>
    {
        public FakeGatewayPaymentRequestValidator() => RuleFor(x => x.Reference).NotEmpty().MaximumLength(64);
    }
}
