using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.DTOs.Auth;
using SuccessInvoice.DTOs.Invoices;
using SuccessInvoice.DTOs.Templates;
using SuccessInvoice.Infrastructure.Storage;
using SuccessInvoice.Repositories.Interfaces;
using SuccessInvoice.Services.Interfaces;
using Xunit;

namespace SuccessInvoice.Tests;

public sealed class DynamicMultiCurrencyTests
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(handler(request));
        }
    }

    [Fact]
    public async Task ExchangeRateService_FetchesCachesAndConvertsCrossCurrency()
    {
        var payload = """{"result":"success","base_code":"USD","rates":{"USD":1,"IDR":16000,"EUR":0.8}}""";
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        });

        using var httpClient = new HttpClient(handler);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = new ExchangeRateService(
            httpClient,
            cache,
            Options.Create(new ExchangeRateSettings { ProviderUrl = "https://fx.test/latest/{base}", CacheDurationMinutes = 10 }),
            NullLogger<ExchangeRateService>.Instance);

        var snap1 = await svc.GetRatesAsync("USD");
        var snap2 = await svc.GetRatesAsync("USD");

        Assert.False(snap1.IsFallback);
        Assert.Equal(1, handler.CallCount); // Cached on second call
        Assert.Equal(16000m, snap2.Rates["IDR"]);

        // 10 USD -> IDR = 160,000 IDR (0 decimals)
        Assert.Equal(160000m, svc.ConvertUsingSnapshot(10m, "USD", "IDR", snap1));
        // 18,000 IDR -> USD = 1.13 USD (rounded AwayFromZero from 1.125)
        Assert.Equal(1.13m, svc.ConvertUsingSnapshot(18000m, "IDR", "USD", snap1));
        // 10 EUR -> IDR = (10 / 0.8) * 16000 = 200,000 IDR
        Assert.Equal(200000m, svc.ConvertUsingSnapshot(10m, "EUR", "IDR", snap1));
    }

    [Fact]
    public async Task ExchangeRateService_WhenProviderFails_FallsBackGracefully()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var httpClient = new HttpClient(handler);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = new ExchangeRateService(
            httpClient,
            cache,
            Options.Create(new ExchangeRateSettings { ProviderUrl = "https://fx.test/latest/{base}" }),
            NullLogger<ExchangeRateService>.Instance);

        var snap = await svc.GetRatesAsync("USD", forceRefresh: true);
        Assert.True(snap.IsFallback);
        Assert.True(snap.Rates.ContainsKey("IDR"));
        Assert.True(snap.Rates["IDR"] > 0m);
    }

    [Fact]
    public async Task InvoiceService_CreateInIdr_WithUsdAndIdrProducts_ConvertsUsdProductAndProductionCost()
    {
        var userId = Guid.NewGuid();
        var fakeUser = new FakeCurrentUserService { UserId = userId };
        await using var db = TestDbHelper.CreateDbContext(fakeUser);

        var rules = new TemplateRulesDto(
            new NumberingRuleDto("INV-{SEQ:4}", 1, 1, SequenceResetFrequency.Never, false),
            new FinancialRuleDto("USD", 14, EnableTax: false, DefaultTaxRate: 0m, TaxMode: "exclusive", AllowItemDiscount: true, AllowInvoiceDiscount: true),
            new ValidationRuleDto(),
            [],
            new TemplateDefaultsDto());

        var template = new InvoiceTemplate
        {
            UserId = userId,
            Name = "Standard Template",
            LayoutSchemaJson = "{}",
            RulesJson = JsonSerializer.Serialize(rules, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }),
            IsActive = true
        };
        var customer = new Customer { UserId = userId, CustomerCode = "C-001", FullName = "PT Maju", IsActive = true };
        var prodA = new Product
        {
            UserId = userId,
            ProductCode = "PROD-A",
            Name = "Product A (USD)",
            UnitOfMeasurement = "pcs",
            BasePrice = 10m,
            ProductionCost = 4m,
            Currency = "USD",
            IsActive = true
        };
        var prodB = new Product
        {
            UserId = userId,
            ProductCode = "PROD-B",
            Name = "Product B (IDR)",
            UnitOfMeasurement = "pcs",
            BasePrice = 50000m,
            ProductionCost = 20000m,
            Currency = "IDR",
            IsActive = true
        };

        db.InvoiceTemplates.Add(template);
        db.Customers.Add(customer);
        db.Products.AddRange(prodA, prodB);
        await db.SaveChangesAsync();

        var liveSnapshot = new ExchangeRateSnapshot(
            "USD",
            new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["USD"] = 1m, ["IDR"] = 16000m },
            DateTime.UtcNow,
            "test-fx",
            IsFallback: false);

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var stubHandler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"rates":{"USD":1,"IDR":16000}}""", Encoding.UTF8, "application/json")
        });
        using var httpClient = new HttpClient(stubHandler);
        var fxService = new ExchangeRateService(
            httpClient,
            cache,
            Options.Create(new ExchangeRateSettings { ProviderUrl = "https://fx.test/latest/{base}" }),
            NullLogger<ExchangeRateService>.Instance);

        var quotaMock = new Mock<IQuotaService>();
        var auditMock = new Mock<IAuditLogService>();
        var blobMock = new Mock<IBlobStorageService>();
        var userStoreMock = new Mock<IUserStore<ApplicationUser>>();
        var userManager = new UserManager<ApplicationUser>(userStoreMock.Object, null!, null!, null!, null!, null!, null!, null!, null!);

        var invoiceService = new InvoiceService(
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
            fxService);

        var request = new InvoiceRequest(
            template.Id,
            customer.Id,
            null,
            new DateOnly(2026, 12, 6),
            new DateOnly(2026, 12, 20),
            DiscountAmount: 0m,
            Notes: null,
            Terms: null,
            CustomFields: null,
            Items:
            [
                new InvoiceItemRequest(prodA.Id, prodA.ProductCode, prodA.Name, null, "pcs", 1m, prodA.BasePrice, 0m, 0m),
                new InvoiceItemRequest(prodB.Id, prodB.ProductCode, prodB.Name, null, "pcs", 1m, prodB.BasePrice, 0m, 0m)
            ],
            Currency: "IDR");

        var created = await invoiceService.CreateAsync(userId, request);

        Assert.Equal("IDR", created.Currency);
        Assert.NotNull(created.ExchangeRateTimestampUtc);
        Assert.Equal(2, created.Items.Count);

        var itemA = created.Items.Single(i => i.ProductCode == "PROD-A");
        Assert.Equal(160000m, itemA.UnitPrice);
        Assert.Equal(160000m, itemA.LineTotal);
        Assert.Equal("USD", itemA.SourceCurrency);
        Assert.Equal(10m, itemA.SourceUnitPrice);
        Assert.Equal(16000m, itemA.ExchangeRateApplied);
        Assert.Equal(64000m, itemA.ProductionCostSnapshot); // 4 USD * 16,000 IDR

        var itemB = created.Items.Single(i => i.ProductCode == "PROD-B");
        Assert.Equal(50000m, itemB.UnitPrice);
        Assert.Equal(50000m, itemB.LineTotal);
        Assert.Equal(20000m, itemB.ProductionCostSnapshot);

        Assert.Equal(210000m, created.TotalAmount);
        Assert.Equal("IDR 210,000", CurrencyCatalog.FormatAmount(created.TotalAmount, created.Currency));
    }

    [Fact]
    public async Task DashboardService_AggregatesIdrAndUsdInvoices_InRequestedRealTimeCurrency()
    {
        var userId = Guid.NewGuid();
        var fakeUser = new FakeCurrentUserService { UserId = userId };
        await using var db = TestDbHelper.CreateDbContext(fakeUser);

        var customer = new Customer { UserId = userId, CustomerCode = "C-001", FullName = "Global Client", IsActive = true };
        var template = new InvoiceTemplate { UserId = userId, Name = "Default", IsActive = true };
        db.Customers.Add(customer);
        db.InvoiceTemplates.Add(template);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        db.Invoices.AddRange(
            new Invoice
            {
                UserId = userId,
                TemplateId = template.Id,
                CustomerId = customer.Id,
                InvoiceNumber = "INV-001",
                Status = InvoiceStatus.Paid,
                IssueDate = today,
                DueDate = today.AddDays(14),
                Currency = "IDR",
                Subtotal = 18000m,
                TotalAmount = 18000m,
                PaidAmount = 18000m,
                IsActive = true,
                Items =
                [
                    new InvoiceItem
                    {
                        ProductCodeSnapshot = "P-IDR",
                        ProductNameSnapshot = "Local Item",
                        UnitOfMeasurementSnapshot = "pcs",
                        Quantity = 1m,
                        UnitPrice = 18000m,
                        LineTotal = 18000m,
                        IsActive = true
                    }
                ]
            },
            new Invoice
            {
                UserId = userId,
                TemplateId = template.Id,
                CustomerId = customer.Id,
                InvoiceNumber = "INV-002",
                Status = InvoiceStatus.Paid,
                IssueDate = today,
                DueDate = today.AddDays(14),
                Currency = "USD",
                Subtotal = 5m,
                TotalAmount = 5m,
                PaidAmount = 5m,
                IsActive = true,
                Items =
                [
                    new InvoiceItem
                    {
                        ProductCodeSnapshot = "P-USD",
                        ProductNameSnapshot = "Global Item",
                        UnitOfMeasurementSnapshot = "pcs",
                        Quantity = 1m,
                        UnitPrice = 5m,
                        LineTotal = 5m,
                        IsActive = true
                    }
                ]
            });
        await db.SaveChangesAsync();

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var stubHandler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"rates":{"USD":1,"IDR":16000}}""", Encoding.UTF8, "application/json")
        });
        using var httpClient = new HttpClient(stubHandler);
        var fxService = new ExchangeRateService(
            httpClient,
            cache,
            Options.Create(new ExchangeRateSettings { ProviderUrl = "https://fx.test/latest/{base}" }),
            NullLogger<ExchangeRateService>.Instance);

        var quotaMock = new Mock<IQuotaService>();
        quotaMock.Setup(q => q.GetQuotaUsageAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new QuotaUsageDto("FREE", "Free Plan", 1, 2, 2, null));

        var dashboardService = new DashboardService(db, quotaMock.Object, fxService);

        // View in USD: 18,000 / 16,000 (= 1.125) + 5.00 = 6.125 -> 6.13 USD
        var usdSummary = await dashboardService.GetSummaryAsync(userId, null, null, "USD");
        Assert.Equal("USD", usdSummary.PrimaryCurrency);
        Assert.Equal(6.13m, usdSummary.TotalRevenuePaid);
        Assert.Equal(6.13m, usdSummary.TotalBilled);
        Assert.False(usdSummary.UsedFallbackRates);
        Assert.Equal(2, usdSummary.CurrencyBreakdown!.Count);

        // View in IDR: 18,000 + (5 * 16,000 = 80,000) = 98,000 IDR
        var idrSummary = await dashboardService.GetSummaryAsync(userId, null, null, "IDR");
        Assert.Equal("IDR", idrSummary.PrimaryCurrency);
        Assert.Equal(98000m, idrSummary.TotalRevenuePaid);
        Assert.Equal(98000m, idrSummary.TotalBilled);

        // Top customer in USD should also reflect 6.13 USD
        var topUsd = await dashboardService.GetTopEntitiesAsync(userId, "USD");
        Assert.Single(topUsd.TopCustomers);
        Assert.Equal(6.13m, topUsd.TopCustomers[0].TotalBilled);
    }
}

