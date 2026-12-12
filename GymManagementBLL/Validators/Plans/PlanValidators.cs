using FluentValidation;
using GymManagementBLL.DTOs.Plans;

namespace GymManagementBLL.Validators.Plans
{
    internal static class PlanRules
    {
        public const int NameMin = 2;
        public const int NameMax = 50;
        public const int DescriptionMin = 5;
        public const int DescriptionMax = 200;
        public const int DurationMin = 1;
        public const int DurationMax = 365;
        public const decimal PriceMax = 100_000m;
        public const int MaxFeatures = 8;
        public const int FeatureTextMax = 80;
    }

    /// <summary>
    /// One feature line: English and/or Arabic text, each at most 80 characters.
    /// A line that is empty in both languages is simply dropped when saving (e.g. an empty row in the form).
    /// </summary>
    public sealed class PlanFeatureDtoValidator : AbstractValidator<PlanFeatureDto>
    {
        public PlanFeatureDtoValidator()
        {
            RuleFor(x => x.TextEn!).Must(t => t.Trim().Length <= PlanRules.FeatureTextMax)
                .WithMessage($"A feature is at most {PlanRules.FeatureTextMax} characters.")
                .When(x => !string.IsNullOrWhiteSpace(x.TextEn));

            RuleFor(x => x.TextAr!).Must(t => t.Trim().Length <= PlanRules.FeatureTextMax)
                .WithMessage($"A feature is at most {PlanRules.FeatureTextMax} characters.")
                .When(x => !string.IsNullOrWhiteSpace(x.TextAr));
        }
    }

    public sealed class CreatePlanRequestValidator : AbstractValidator<CreatePlanRequest>
    {
        public CreatePlanRequestValidator()
        {
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.Name).NotEmpty().Length(PlanRules.NameMin, PlanRules.NameMax);
            RuleFor(x => x.Description).NotEmpty().Length(PlanRules.DescriptionMin, PlanRules.DescriptionMax);
            RuleFor(x => x.NameAr!).Length(PlanRules.NameMin, PlanRules.NameMax).When(x => !string.IsNullOrWhiteSpace(x.NameAr));
            RuleFor(x => x.DescriptionAr).MaximumLength(PlanRules.DescriptionMax);
            RuleFor(x => x.DurationDays).InclusiveBetween(PlanRules.DurationMin, PlanRules.DurationMax);
            RuleFor(x => x.Price).GreaterThan(0).LessThanOrEqualTo(PlanRules.PriceMax).PrecisionScale(10, 2, true);
            RuleFor(x => x.Features!.Count).LessThanOrEqualTo(PlanRules.MaxFeatures)
                .OverridePropertyName("Features").WithMessage($"At most {PlanRules.MaxFeatures} features.")
                .When(x => x.Features is not null);
            RuleForEach(x => x.Features).SetValidator(new PlanFeatureDtoValidator()).When(x => x.Features is not null);
        }
    }

    public sealed class UpdatePlanRequestValidator : AbstractValidator<UpdatePlanRequest>
    {
        public UpdatePlanRequestValidator()
        {
            RuleLevelCascadeMode = CascadeMode.Stop;

            RuleFor(x => x.Name).NotEmpty().Length(PlanRules.NameMin, PlanRules.NameMax);
            RuleFor(x => x.Description).NotEmpty().Length(PlanRules.DescriptionMin, PlanRules.DescriptionMax);
            RuleFor(x => x.NameAr!).Length(PlanRules.NameMin, PlanRules.NameMax).When(x => !string.IsNullOrWhiteSpace(x.NameAr));
            RuleFor(x => x.DescriptionAr).MaximumLength(PlanRules.DescriptionMax);
            RuleFor(x => x.DurationDays).InclusiveBetween(PlanRules.DurationMin, PlanRules.DurationMax);
            RuleFor(x => x.Price).GreaterThan(0).LessThanOrEqualTo(PlanRules.PriceMax).PrecisionScale(10, 2, true);
            RuleFor(x => x.Features!.Count).LessThanOrEqualTo(PlanRules.MaxFeatures)
                .OverridePropertyName("Features").WithMessage($"At most {PlanRules.MaxFeatures} features.")
                .When(x => x.Features is not null);
            RuleForEach(x => x.Features).SetValidator(new PlanFeatureDtoValidator()).When(x => x.Features is not null);
        }
    }
}
