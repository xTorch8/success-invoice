using FluentValidation;
using SuccessInvoice.DTOs.Customers;
using SuccessInvoice.DTOs.Products;

namespace SuccessInvoice.Validators;

public sealed class CustomerRequestValidator : AbstractValidator<CustomerRequest>
{
    public CustomerRequestValidator()
    {
        RuleFor(x => x.CustomerCode).NotEmpty().MaximumLength(64);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.PhoneNumber).MaximumLength(50).When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        RuleFor(x => x.Address).MaximumLength(500).When(x => !string.IsNullOrWhiteSpace(x.Address));
        RuleFor(x => x.TaxId).MaximumLength(100).When(x => !string.IsNullOrWhiteSpace(x.TaxId));
        RuleFor(x => x.OtherInformation)
            .Must(d => d is null || d.Count <= 30)
            .WithMessage("Other Information cannot exceed 30 dynamic fields.")
            .Must(d => d is null || d.All(kv => (kv.Key?.Trim().Length ?? 0) <= 100 && (kv.Value?.Trim().Length ?? 0) <= 500))
            .WithMessage("Other Information field names must be <= 100 characters and values <= 500 characters.");
    }
}

public sealed class ProductRequestValidator : AbstractValidator<ProductRequest>
{
    public ProductRequestValidator()
    {
        RuleFor(x => x.ProductCode).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000).When(x => !string.IsNullOrWhiteSpace(x.Description));
        RuleFor(x => x.UnitOfMeasurement).NotEmpty().MaximumLength(50);
        RuleFor(x => x.ProductionCost).GreaterThanOrEqualTo(0m).When(x => x.ProductionCost.HasValue);
        RuleFor(x => x.BasePrice).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.DefaultTaxRate).InclusiveBetween(0m, 100m).When(x => x.DefaultTaxRate.HasValue);
        RuleFor(x => x.Currency)
            .Matches("^[A-Za-z]{3}$")
            .WithMessage("Currency must be a valid 3-letter ISO 4217 code (e.g., USD, IDR, EUR).")
            .When(x => !string.IsNullOrWhiteSpace(x.Currency));
        RuleFor(x => x.OtherInformation)
            .Must(d => d is null || d.Count <= 30)
            .WithMessage("Other Information cannot exceed 30 dynamic fields.")
            .Must(d => d is null || d.All(kv => (kv.Key?.Trim().Length ?? 0) <= 100 && (kv.Value?.Trim().Length ?? 0) <= 500))
            .WithMessage("Other Information field names must be <= 100 characters and values <= 500 characters.");
    }
}

