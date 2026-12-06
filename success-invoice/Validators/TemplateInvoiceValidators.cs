using FluentValidation;
using SuccessInvoice.DTOs.Invoices;
using SuccessInvoice.DTOs.Templates;

namespace SuccessInvoice.Validators;

public sealed class InvoiceTemplateRequestValidator : AbstractValidator<InvoiceTemplateRequest>
{
    public InvoiceTemplateRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(500).When(x => !string.IsNullOrWhiteSpace(x.Description));
        RuleFor(x => x.LayoutSchema)
            .Must(ls => ls.GetRawText().Length <= 262_144)
            .WithMessage("Template layout schema cannot exceed 256 KB.");
        RuleFor(x => x.Rules).NotNull();
        RuleFor(x => x.Rules.Numbering).NotNull();
        RuleFor(x => x.Rules.Financials).NotNull();
        RuleFor(x => x.Rules.Financials.Currency)
            .NotEmpty()
            .Matches("^[A-Za-z]{3}$")
            .WithMessage("Currency must be a valid 3-letter ISO 4217 code (e.g., USD, IDR, EUR).");
        RuleFor(x => x.Rules.Financials.DefaultTaxRate).InclusiveBetween(0m, 100m);
        RuleFor(x => x.Rules.Financials.DefaultDueDays).InclusiveBetween(0, 365);
    }
}

public sealed class InvoiceRequestValidator : AbstractValidator<InvoiceRequest>
{
    public InvoiceRequestValidator()
    {
        RuleFor(x => x.TemplateId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Currency)
            .Matches("^[A-Za-z]{3}$")
            .WithMessage("Invoice currency must be a valid 3-letter ISO 4217 code (e.g., USD, IDR, EUR).")
            .When(x => !string.IsNullOrWhiteSpace(x.Currency));
        RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.Notes).MaximumLength(2000).When(x => !string.IsNullOrWhiteSpace(x.Notes));
        RuleFor(x => x.Terms).MaximumLength(2000).When(x => !string.IsNullOrWhiteSpace(x.Terms));
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("An invoice must contain at least one line item.")
            .Must(items => items.Count <= 500).WithMessage("An invoice cannot contain more than 500 line items.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductName).NotEmpty().MaximumLength(200);
            item.RuleFor(i => i.UnitOfMeasurement).NotEmpty().MaximumLength(50);
            item.RuleFor(i => i.Quantity).GreaterThan(0m);
            item.RuleFor(i => i.UnitPrice).GreaterThanOrEqualTo(0m);
            item.RuleFor(i => i.DiscountAmount).InclusiveBetween(0m, 100m);
            item.RuleFor(i => i.TaxRate).InclusiveBetween(0m, 100m);
        });
    }
}

public sealed class UpdateInvoiceStatusRequestValidator : AbstractValidator<UpdateInvoiceStatusRequest>
{
    public UpdateInvoiceStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.PaidAmount).GreaterThanOrEqualTo(0m).When(x => x.PaidAmount.HasValue);
    }
}

