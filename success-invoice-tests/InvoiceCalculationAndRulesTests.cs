using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moq;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.Domain.Exceptions;
using SuccessInvoice.DTOs.Invoices;
using SuccessInvoice.DTOs.Templates;
using SuccessInvoice.Infrastructure.Storage;
using SuccessInvoice.Repositories.Interfaces;
using SuccessInvoice.Services.Interfaces;
using Xunit;

namespace SuccessInvoice.Tests;

public sealed class InvoiceCalculationAndRulesTests
{
    [Fact]
    public void ComputeFinancials_ExclusiveTax_ComputesCorrectTotals()
    {
        var rules = new TemplateRulesDto(
            new NumberingRuleDto(),
            new FinancialRuleDto("USD", 14, EnableTax: true, DefaultTaxRate: 10m, TaxMode: "exclusive", AllowItemDiscount: true, AllowInvoiceDiscount: true),
            new ValidationRuleDto(),
            [],
            new TemplateDefaultsDto());

        var request = new InvoiceRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 15),
            DiscountAmount: 10m,
            Notes: null,
            Terms: null,
            CustomFields: null,
            Items:
            [
                new InvoiceItemRequest(null, "P1", "Consulting", null, "hr", Quantity: 2m, UnitPrice: 100m, DiscountAmount: 10m, TaxRate: 10m)
            ]);

        var (items, subtotal, invDiscount, tax, total) = InvoiceService.ComputeFinancials(request, rules, []);

        Assert.Single(items);
        Assert.Equal(180m, subtotal);     // 2 * 100 - 10% (20)
        Assert.Equal(10m, invDiscount);
        Assert.Equal(18m, tax);           // 10% of 180
        Assert.Equal(188m, total);        // 180 - 10 + 18
        Assert.Equal(198m, items[0].LineTotal);
    }

    [Fact]
    public void ComputeFinancials_InclusiveTax_ExtractsEmbeddedTaxWithoutDoubleAdding()
    {
        var rules = new TemplateRulesDto(
            new NumberingRuleDto(),
            new FinancialRuleDto("USD", 14, EnableTax: true, DefaultTaxRate: 10m, TaxMode: "inclusive", AllowItemDiscount: false, AllowInvoiceDiscount: false),
            new ValidationRuleDto(),
            [],
            new TemplateDefaultsDto());

        var request = new InvoiceRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 15),
            DiscountAmount: 50m, // Disallowed by template rule
            Notes: null,
            Terms: null,
            CustomFields: null,
            Items:
            [
                new InvoiceItemRequest(null, "P1", "Widget", null, "pcs", Quantity: 1m, UnitPrice: 110m, DiscountAmount: 10m, TaxRate: 10m)
            ]);

        var (_, subtotal, invDiscount, tax, total) = InvoiceService.ComputeFinancials(request, rules, []);

        Assert.Equal(110m, subtotal);
        Assert.Equal(0m, invDiscount);
        Assert.Equal(10m, tax);
        Assert.Equal(110m, total);
    }

    [Fact]
    public async Task CreateAsync_ViolatesTemplateRequiredCustomField_ThrowsValidationAppException()
    {
        var userId = Guid.NewGuid();
        var fakeUser = new FakeCurrentUserService { UserId = userId };
        await using var db = TestDbHelper.CreateDbContext(fakeUser);

        var rules = new TemplateRulesDto(
            new NumberingRuleDto("INV-{SEQ:4}", 1, 1, SequenceResetFrequency.Never, false),
            new FinancialRuleDto("USD", 14, true, 10m, "exclusive", true, true),
            new ValidationRuleDto(RequireCustomerEmail: true, RequireCustomerAddress: false, RequireNotes: false, RequireTerms: false),
            [new CustomFieldDefinitionDto("po_number", "PO Number", "text", Required: true)],
            new TemplateDefaultsDto());

        var template = new InvoiceTemplate
        {
            UserId = userId,
            Name = "Strict Template",
            LayoutSchemaJson = "{}",
            RulesJson = JsonSerializer.Serialize(rules, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }),
            IsActive = true
        };
        var customerWithoutEmail = new Customer
        {
            UserId = userId,
            CustomerCode = "C-001",
            FullName = "No Email Corp",
            Email = null,
            IsActive = true
        };
        db.InvoiceTemplates.Add(template);
        db.Customers.Add(customerWithoutEmail);
        await db.SaveChangesAsync();

        var quotaMock = new Mock<IQuotaService>();
        var auditMock = new Mock<IAuditLogService>();
        var blobMock = new Mock<IBlobStorageService>();
        var userStoreMock = new Mock<IUserStore<ApplicationUser>>();
        var userManager = new UserManager<ApplicationUser>(userStoreMock.Object, null!, null!, null!, null!, null!, null!, null!, null!);

        var fxMock = new Mock<IExchangeRateService>();
        var service = new InvoiceService(
            new InvoiceRepository(db),
            new InvoiceTemplateRepository(db),
            new CustomerRepository(db),
            new ProductRepository(db),
            quotaMock.Object,
            new NumberingRuleEngine(),
            new PdfGeneratorService(),
            blobMock.Object,
            auditMock.Object,
            userManager,
            Options.Create(new StorageSettings()),
            fxMock.Object);

        var req = new InvoiceRequest(
            template.Id,
            customerWithoutEmail.Id,
            null,
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 15),
            0m,
            null,
            null,
            CustomFields: [],
            Items: [new InvoiceItemRequest(null, "P1", "Item 1", null, "pcs", 1m, 50m, 0m, 0m)]);

        await Assert.ThrowsAsync<ValidationAppException>(() => service.CreateAsync(userId, req));
    }
}

