using Billing.Application.DTOs;
using FluentValidation;

namespace Billing.Application.Validation;

public class CreateCustomerRequestValidator : AbstractValidator<CreateCustomerRequest>
{
    public CreateCustomerRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
    }
}

public class CreateSubscriptionRequestValidator : AbstractValidator<CreateSubscriptionRequest>
{
    private static readonly HashSet<string> SupportedCurrencies = new(StringComparer.OrdinalIgnoreCase)
    {
        "USD", "EUR", "GBP", "INR"
    };

    public CreateSubscriptionRequestValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.PlanCode).NotEmpty().MaximumLength(50).Matches("^[a-zA-Z0-9_-]+$")
            .WithMessage("PlanCode may contain only letters, digits, hyphens, and underscores.");
        RuleFor(x => x.PriceAmount).GreaterThan(0).LessThanOrEqualTo(1_000_000);
        RuleFor(x => x.Currency).NotEmpty()
            .Must(c => SupportedCurrencies.Contains(c))
            .WithMessage("Currency must be one of: USD, EUR, GBP, INR.");
        RuleFor(x => x.Interval).IsInEnum();
    }
}
