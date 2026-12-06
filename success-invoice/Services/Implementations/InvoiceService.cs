using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.Domain.Exceptions;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Invoices;
using SuccessInvoice.DTOs.Templates;
using SuccessInvoice.Infrastructure.Storage;
using SuccessInvoice.Repositories.Interfaces;

namespace SuccessInvoice.Services.Interfaces;

public interface IInvoiceService
{
    Task<PagedResult<InvoiceSummaryDto>> GetPagedAsync(Guid userId, InvoiceQueryRequest query, CancellationToken cancellationToken = default);
    Task<InvoiceDetailDto> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<InvoiceDetailDto> CreateAsync(Guid userId, InvoiceRequest request, CancellationToken cancellationToken = default);
    Task<InvoiceDetailDto> UpdateAsync(Guid userId, Guid id, InvoiceRequest request, CancellationToken cancellationToken = default);
    Task<InvoiceDetailDto> UpdateStatusAsync(Guid userId, Guid id, UpdateInvoiceStatusRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<(byte[] PdfBytes, string FileName)> GetOrGeneratePdfAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}

public sealed class InvoiceService(
    IInvoiceRepository invoiceRepo,
    IInvoiceTemplateRepository templateRepo,
    ICustomerRepository customerRepo,
    IProductRepository productRepo,
    IQuotaService quotaService,
    INumberingRuleEngine numberingRuleEngine,
    IPdfGeneratorService pdfGenerator,
    IBlobStorageService blobStorage,
    IAuditLogService auditLogService,
    UserManager<ApplicationUser> userManager,
    IOptions<StorageSettings> storageOptions,
    IExchangeRateService exchangeRateService) : IInvoiceService
{
    private readonly StorageSettings _storageSettings = storageOptions.Value;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public async Task<PagedResult<InvoiceSummaryDto>> GetPagedAsync(Guid userId, InvoiceQueryRequest query, CancellationToken cancellationToken = default)
    {
        var paged = await invoiceRepo.GetPagedAsync(userId, query, cancellationToken);
        return new PagedResult<InvoiceSummaryDto>
        {
            Items = paged.Items.Select(MapToSummary).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            SortBy = paged.SortBy,
            SortDirection = paged.SortDirection
        };
    }

    public async Task<InvoiceDetailDto> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var invoice = await invoiceRepo.GetByIdWithDetailsAsync(userId, id, cancellationToken)
                      ?? throw new NotFoundException("Invoice not found.", "INVOICE_NOT_FOUND");
        return MapToDetail(invoice);
    }

    public async Task<InvoiceDetailDto> CreateAsync(Guid userId, InvoiceRequest request, CancellationToken cancellationToken = default)
    {
        await quotaService.EnsureCanCreateInvoiceAsync(userId, cancellationToken);

        var template = await templateRepo.GetByIdAsync(userId, request.TemplateId, cancellationToken)
                       ?? throw new NotFoundException("Selected invoice template not found.", "TEMPLATE_NOT_FOUND");

        var customer = await customerRepo.GetByIdAsync(userId, request.CustomerId, cancellationToken)
                       ?? throw new NotFoundException("Selected customer not found.", "CUSTOMER_NOT_FOUND");

        var rules = InvoiceTemplateService.DeserializeRules(template.RulesJson);
        ValidateAgainstTemplateRules(request, customer, rules);

        // Determine invoice number using user-defined template numbering rule
        string invoiceNumber;
        if (!string.IsNullOrWhiteSpace(request.ManualInvoiceNumber))
        {
            if (!rules.Numbering.AllowManualOverride)
            {
                throw new BadRequestException(
                    "Manual invoice numbering is disabled by the selected invoice template rules.",
                    "MANUAL_NUMBER_NOT_ALLOWED");
            }
            invoiceNumber = request.ManualInvoiceNumber.Trim();
        }
        else
        {
            var (generated, nextSeq, resetKey) = numberingRuleEngine.GenerateNext(
                rules.Numbering,
                template.NextSequenceNumber,
                template.LastSequenceResetKey,
                request.IssueDate,
                customer.CustomerCode);

            invoiceNumber = generated;
            template.NextSequenceNumber = nextSeq;
            template.LastSequenceResetKey = resetKey;
        }

        if (await invoiceRepo.ExistsByNumberAsync(userId, invoiceNumber, null, cancellationToken))
        {
            throw new ConflictException($"Invoice number '{invoiceNumber}' already exists.", "INVOICE_NUMBER_EXISTS");
        }

        var productLookup = await LoadProductLookupAsync(userId, request.Items, cancellationToken);
        var invoiceCurrency = CurrencyCatalog.Normalize(
            !string.IsNullOrWhiteSpace(request.Currency) ? request.Currency : rules.Financials.Currency);

        ExchangeRateSnapshot? fxSnapshot = null;
        if (NeedsCurrencyConversion(request.Items, productLookup, invoiceCurrency))
        {
            fxSnapshot = await exchangeRateService.GetRatesAsync("USD", forceRefresh: false, cancellationToken);
        }

        var (items, subtotal, invoiceDiscount, taxAmount, totalAmount) = ComputeFinancials(
            request, rules, productLookup, invoiceCurrency, fxSnapshot, exchangeRateService);

        var dueDate = request.DueDate ?? request.IssueDate.AddDays(Math.Max(0, rules.Financials.DefaultDueDays));
        var notes = request.Notes ?? rules.Defaults.Notes;
        var terms = request.Terms ?? rules.Defaults.Terms;

        var invoice = new Invoice
        {
            UserId = userId,
            TemplateId = template.Id,
            CustomerId = customer.Id,
            InvoiceNumber = invoiceNumber,
            Status = InvoiceStatus.Draft,
            IssueDate = request.IssueDate,
            DueDate = dueDate,
            Currency = invoiceCurrency,
            ExchangeRateTimestampUtc = fxSnapshot?.FetchedAtUtc,
            Subtotal = subtotal,
            DiscountAmount = invoiceDiscount,
            TaxAmount = taxAmount,
            TotalAmount = totalAmount,
            PaidAmount = 0m,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Terms = string.IsNullOrWhiteSpace(terms) ? null : terms.Trim(),
            CustomFieldsJson = SerializeCustomFields(request.CustomFields, rules.CustomFields),
            CustomerSnapshotJson = BuildCustomerSnapshot(customer),
            TemplateSnapshotJson = BuildTemplateSnapshot(template, rules),
            PdfRevision = 1,
            IsActive = true,
            Items = items
        };

        await invoiceRepo.AddAsync(invoice, cancellationToken);
        await invoiceRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("INVOICE_CREATED", "Invoice", invoice.Id.ToString(),
            new { invoice.InvoiceNumber, invoice.TotalAmount, invoice.Currency, TemplateId = template.Id },
            cancellationToken: cancellationToken);

        var loaded = await invoiceRepo.GetByIdWithDetailsAsync(userId, invoice.Id, cancellationToken) ?? invoice;
        return MapToDetail(loaded);
    }

    public async Task<InvoiceDetailDto> UpdateAsync(Guid userId, Guid id, InvoiceRequest request, CancellationToken cancellationToken = default)
    {
        var invoice = await invoiceRepo.GetByIdWithDetailsAsync(userId, id, cancellationToken)
                      ?? throw new NotFoundException("Invoice not found.", "INVOICE_NOT_FOUND");

        if (invoice.Status == InvoiceStatus.Cancelled)
        {
            throw new BadRequestException("Cancelled invoices cannot be edited.", "INVOICE_CANCELLED");
        }

        var template = await templateRepo.GetByIdAsync(userId, request.TemplateId, cancellationToken)
                       ?? throw new NotFoundException("Selected invoice template not found.", "TEMPLATE_NOT_FOUND");

        var customer = await customerRepo.GetByIdAsync(userId, request.CustomerId, cancellationToken)
                       ?? throw new NotFoundException("Selected customer not found.", "CUSTOMER_NOT_FOUND");

        var rules = InvoiceTemplateService.DeserializeRules(template.RulesJson);
        ValidateAgainstTemplateRules(request, customer, rules);

        if (!string.IsNullOrWhiteSpace(request.ManualInvoiceNumber) &&
            !string.Equals(request.ManualInvoiceNumber.Trim(), invoice.InvoiceNumber, StringComparison.OrdinalIgnoreCase))
        {
            if (!rules.Numbering.AllowManualOverride)
                throw new BadRequestException("Manual invoice numbering is disabled by the template rules.", "MANUAL_NUMBER_NOT_ALLOWED");

            var newNum = request.ManualInvoiceNumber.Trim();
            if (await invoiceRepo.ExistsByNumberAsync(userId, newNum, id, cancellationToken))
                throw new ConflictException($"Invoice number '{newNum}' already exists.", "INVOICE_NUMBER_EXISTS");

            invoice.InvoiceNumber = newNum;
        }

        var productLookup = await LoadProductLookupAsync(userId, request.Items, cancellationToken);
        var invoiceCurrency = CurrencyCatalog.Normalize(
            !string.IsNullOrWhiteSpace(request.Currency) ? request.Currency : rules.Financials.Currency);

        ExchangeRateSnapshot? fxSnapshot = null;
        if (NeedsCurrencyConversion(request.Items, productLookup, invoiceCurrency))
        {
            fxSnapshot = await exchangeRateService.GetRatesAsync("USD", forceRefresh: false, cancellationToken);
        }

        var (newItems, subtotal, invoiceDiscount, taxAmount, totalAmount) = ComputeFinancials(
            request, rules, productLookup, invoiceCurrency, fxSnapshot, exchangeRateService);

        invoice.TemplateId = template.Id;
        invoice.CustomerId = customer.Id;
        invoice.IssueDate = request.IssueDate;
        invoice.DueDate = request.DueDate ?? request.IssueDate.AddDays(Math.Max(0, rules.Financials.DefaultDueDays));
        invoice.Currency = invoiceCurrency;
        if (fxSnapshot is not null)
        {
            invoice.ExchangeRateTimestampUtc = fxSnapshot.FetchedAtUtc;
        }
        invoice.Subtotal = subtotal;
        invoice.DiscountAmount = invoiceDiscount;
        invoice.TaxAmount = taxAmount;
        invoice.TotalAmount = totalAmount;
        invoice.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        invoice.Terms = string.IsNullOrWhiteSpace(request.Terms) ? null : request.Terms.Trim();
        invoice.CustomFieldsJson = SerializeCustomFields(request.CustomFields, rules.CustomFields);
        invoice.CustomerSnapshotJson = BuildCustomerSnapshot(customer);
        invoice.TemplateSnapshotJson = BuildTemplateSnapshot(template, rules);
        invoice.PdfBlobPath = null; // Invalidate cached PDF
        invoice.PdfRevision += 1;

        invoice.Items.Clear();
        foreach (var item in newItems)
        {
            invoice.Items.Add(item);
        }

        await invoiceRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("INVOICE_UPDATED", "Invoice", invoice.Id.ToString(),
            new { invoice.InvoiceNumber, invoice.TotalAmount, invoice.PdfRevision },
            cancellationToken: cancellationToken);

        var reloaded = await invoiceRepo.GetByIdWithDetailsAsync(userId, invoice.Id, cancellationToken) ?? invoice;
        return MapToDetail(reloaded);
    }

    public async Task<InvoiceDetailDto> UpdateStatusAsync(Guid userId, Guid id, UpdateInvoiceStatusRequest request, CancellationToken cancellationToken = default)
    {
        var invoice = await invoiceRepo.GetByIdWithDetailsAsync(userId, id, cancellationToken)
                      ?? throw new NotFoundException("Invoice not found.", "INVOICE_NOT_FOUND");

        var previous = invoice.Status;
        invoice.Status = request.Status;

        if (request.Status == InvoiceStatus.Paid)
        {
            invoice.PaidAmount = request.PaidAmount ?? invoice.TotalAmount;
            invoice.PaidAt = request.PaidAt ?? DateTime.UtcNow;
        }
        else if (request.PaidAmount.HasValue)
        {
            invoice.PaidAmount = Math.Clamp(request.PaidAmount.Value, 0m, invoice.TotalAmount);
        }

        invoice.PdfBlobPath = null; // Regenerate PDF with updated status badge
        invoice.PdfRevision += 1;

        await invoiceRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("INVOICE_STATUS_CHANGED", "Invoice", invoice.Id.ToString(),
            new { invoice.InvoiceNumber, PreviousStatus = previous.ToString(), NewStatus = invoice.Status.ToString(), invoice.PaidAmount },
            cancellationToken: cancellationToken);

        return MapToDetail(invoice);
    }

    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var invoice = await invoiceRepo.GetByIdWithDetailsAsync(userId, id, cancellationToken)
                      ?? throw new NotFoundException("Invoice not found.", "INVOICE_NOT_FOUND");

        invoice.IsActive = false;
        foreach (var item in invoice.Items)
        {
            item.IsActive = false;
        }

        await invoiceRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("INVOICE_DELETED", "Invoice", invoice.Id.ToString(),
            new { invoice.InvoiceNumber }, cancellationToken: cancellationToken);
    }

    public async Task<(byte[] PdfBytes, string FileName)> GetOrGeneratePdfAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var invoice = await invoiceRepo.GetByIdWithDetailsAsync(userId, id, cancellationToken)
                      ?? throw new NotFoundException("Invoice not found.", "INVOICE_NOT_FOUND");

        var owner = await userManager.FindByIdAsync(userId.ToString())
                    ?? throw new NotFoundException("Invoice owner not found.");

        var safeFileName = $"Invoice_{string.Concat(invoice.InvoiceNumber.Split(Path.GetInvalidFileNameChars()))}.pdf";

        // Use cached PDF only if it exists and neither the owner's company branding nor a draft's template changed after invoice update
        var ownerUpdatedAfter = owner.UpdatedAt > invoice.UpdatedAt;
        var draftTemplateUpdated = invoice.Status == InvoiceStatus.Draft &&
                                   invoice.Template is not null &&
                                   invoice.Template.UpdatedAt > invoice.UpdatedAt;

        if (!string.IsNullOrWhiteSpace(invoice.PdfBlobPath) && !ownerUpdatedAfter && !draftTemplateUpdated)
        {
            var cached = await blobStorage.DownloadAsync(_storageSettings.InvoicePdfsContainer, invoice.PdfBlobPath, cancellationToken);
            if (cached is not null)
            {
                using var ms = new MemoryStream();
                await cached.Content.CopyToAsync(ms, cancellationToken);
                return (ms.ToArray(), safeFileName);
            }
        }

        // For Draft invoices whose template was updated, refresh the template snapshot so PDF matches Live Preview 1:1
        if (draftTemplateUpdated && invoice.Template is not null)
        {
            var latestRules = InvoiceTemplateService.DeserializeRules(invoice.Template.RulesJson);
            invoice.TemplateSnapshotJson = BuildTemplateSnapshot(invoice.Template, latestRules);
        }

        byte[]? logoBytes = null;
        var preferredLogoPath = !string.IsNullOrWhiteSpace(owner.CompanyLogoBlobPath)
            ? owner.CompanyLogoBlobPath
            : invoice.Template?.LogoBlobPath;

        if (!string.IsNullOrWhiteSpace(preferredLogoPath))
        {
            var logo = await blobStorage.DownloadAsync(_storageSettings.TemplateAssetsContainer, preferredLogoPath, cancellationToken);
            if (logo is not null)
            {
                using var logoMs = new MemoryStream();
                await logo.Content.CopyToAsync(logoMs, cancellationToken);
                logoBytes = logoMs.ToArray();
            }
        }

        var embeddedImages = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var snapDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(invoice.TemplateSnapshotJson) ? "{}" : invoice.TemplateSnapshotJson);
            if (snapDoc.RootElement.TryGetProperty("layoutSchema", out var ls) &&
                ls.TryGetProperty("elements", out var els) &&
                els.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in els.EnumerateArray())
                {
                    if (el.TryGetProperty("type", out var t) && t.GetString() == "image" &&
                        el.TryGetProperty("props", out var p) &&
                        p.TryGetProperty("blobPath", out var bp))
                    {
                        var path = bp.GetString();
                        if (!string.IsNullOrWhiteSpace(path) && !embeddedImages.ContainsKey(path))
                        {
                            var img = await blobStorage.DownloadAsync(_storageSettings.TemplateAssetsContainer, path, cancellationToken);
                            if (img is not null)
                            {
                                using var imgMs = new MemoryStream();
                                await img.Content.CopyToAsync(imgMs, cancellationToken);
                                embeddedImages[path] = imgMs.ToArray();
                            }
                        }
                    }
                }
            }
        }
        catch { /* Ignore malformed snapshot image paths */ }

        var pdfBytes = pdfGenerator.GenerateInvoicePdf(invoice, owner, logoBytes, embeddedImages);
        invoice.PdfRevision += 1;
        var blobPath = $"users/{userId}/invoices/{invoice.IssueDate:yyyy}/{invoice.IssueDate:MM}/{invoice.Id}_v{invoice.PdfRevision}.pdf";

        using var uploadStream = new MemoryStream(pdfBytes);
        await blobStorage.UploadAsync(
            _storageSettings.InvoicePdfsContainer,
            blobPath,
            uploadStream,
            "application/pdf",
            new Dictionary<string, string>
            {
                ["userId"] = userId.ToString(),
                ["invoiceId"] = invoice.Id.ToString(),
                ["invoiceNumber"] = invoice.InvoiceNumber
            },
            cancellationToken);

        invoice.PdfBlobPath = blobPath;
        await invoiceRepo.SaveChangesAsync(cancellationToken);

        return (pdfBytes, safeFileName);
    }

    private async Task<Dictionary<Guid, Product>> LoadProductLookupAsync(
        Guid userId,
        IReadOnlyList<InvoiceItemRequest> items,
        CancellationToken cancellationToken)
    {
        var productIds = items.Where(i => i.ProductId.HasValue).Select(i => i.ProductId!.Value).Distinct().ToList();
        if (productIds.Count == 0) return [];
        var products = await productRepo.GetByIdsAsync(userId, productIds, cancellationToken);
        return products.ToDictionary(p => p.Id);
    }

    private static void ValidateAgainstTemplateRules(InvoiceRequest request, Customer customer, TemplateRulesDto rules)
    {
        var errors = new Dictionary<string, List<string>>();

        void AddError(string key, string message)
        {
            if (!errors.TryGetValue(key, out var list))
            {
                list = [];
                errors[key] = list;
            }
            list.Add(message);
        }

        if (rules.Validation.RequireCustomerEmail && string.IsNullOrWhiteSpace(customer.Email))
            AddError("customerId", "The selected template requires the customer to have an email address.");

        if (rules.Validation.RequireCustomerAddress && string.IsNullOrWhiteSpace(customer.Address))
            AddError("customerId", "The selected template requires the customer to have an address.");

        if (rules.Validation.RequireNotes && string.IsNullOrWhiteSpace(request.Notes))
            AddError("notes", "Notes are required by the selected invoice template.");

        if (rules.Validation.RequireTerms && string.IsNullOrWhiteSpace(request.Terms))
            AddError("terms", "Terms & Conditions are required by the selected invoice template.");

        if (!rules.Financials.AllowInvoiceDiscount && request.DiscountAmount > 0m)
            AddError("discountAmount", "Invoice-level discounts are disabled by the selected template.");

        if (!rules.Financials.AllowItemDiscount && request.Items.Any(i => i.DiscountAmount > 0m))
            AddError("items", "Line-item discounts are disabled by the selected template.");

        var customFieldValues = request.CustomFields ?? [];
        foreach (var field in rules.CustomFields)
        {
            customFieldValues.TryGetValue(field.Key, out var value);
            if (field.Required && string.IsNullOrWhiteSpace(value))
            {
                AddError($"customFields.{field.Key}", $"Field '{field.Label}' is required by the selected template.");
            }
            else if (!string.IsNullOrWhiteSpace(value) &&
                     string.Equals(field.Type, "select", StringComparison.OrdinalIgnoreCase) &&
                     field.Options is { Count: > 0 } &&
                     !field.Options.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                AddError($"customFields.{field.Key}", $"Field '{field.Label}' must be one of: {string.Join(", ", field.Options)}.");
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationAppException(
                errors.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray()),
                "Invoice does not satisfy the selected Master Invoice Template rules.");
        }
    }

    private static bool NeedsCurrencyConversion(
        IReadOnlyList<InvoiceItemRequest> items,
        Dictionary<Guid, Product> productLookup,
        string invoiceCurrency)
    {
        foreach (var item in items)
        {
            if (item.ProductId.HasValue &&
                productLookup.TryGetValue(item.ProductId.Value, out var product) &&
                !string.Equals(CurrencyCatalog.Normalize(product.Currency), invoiceCurrency, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(item.SourceCurrency) &&
                !string.Equals(CurrencyCatalog.Normalize(item.SourceCurrency), invoiceCurrency, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public static (List<InvoiceItem> Items, decimal Subtotal, decimal InvoiceDiscount, decimal TaxAmount, decimal TotalAmount) ComputeFinancials(
        InvoiceRequest request,
        TemplateRulesDto rules,
        Dictionary<Guid, Product> productLookup,
        string? invoiceCurrency = null,
        ExchangeRateSnapshot? fxSnapshot = null,
        IExchangeRateService? exchangeRateService = null)
    {
        var targetCurrency = CurrencyCatalog.Normalize(
            !string.IsNullOrWhiteSpace(invoiceCurrency)
                ? invoiceCurrency
                : (!string.IsNullOrWhiteSpace(request.Currency) ? request.Currency : rules.Financials.Currency));
        var decimals = CurrencyCatalog.GetDecimalPlaces(targetCurrency);

        var items = new List<InvoiceItem>();
        decimal subtotal = 0m;
        decimal totalTax = 0m;
        var isInclusiveTax = string.Equals(rules.Financials.TaxMode, "inclusive", StringComparison.OrdinalIgnoreCase);

        for (var i = 0; i < request.Items.Count; i++)
        {
            var reqItem = request.Items[i];
            Product? matchedProduct = reqItem.ProductId.HasValue && productLookup.TryGetValue(reqItem.ProductId.Value, out var p)
                ? p
                : null;

            string? sourceCurrency = !string.IsNullOrWhiteSpace(reqItem.SourceCurrency)
                ? CurrencyCatalog.Normalize(reqItem.SourceCurrency)
                : (matchedProduct is not null ? CurrencyCatalog.Normalize(matchedProduct.Currency) : null);

            decimal? sourceUnitPrice = reqItem.SourceUnitPrice ?? matchedProduct?.BasePrice;
            decimal? exchangeRateApplied = reqItem.ExchangeRateApplied;
            decimal effectiveUnitPrice = reqItem.UnitPrice;

            // Convert product price automatically when source currency differs from invoice currency and client hasn't already applied a rate
            if (!string.IsNullOrWhiteSpace(sourceCurrency) &&
                !string.Equals(sourceCurrency, targetCurrency, StringComparison.OrdinalIgnoreCase) &&
                fxSnapshot is not null &&
                exchangeRateService is not null)
            {
                var liveRate = exchangeRateService.GetRate(sourceCurrency, targetCurrency, fxSnapshot);
                if (!exchangeRateApplied.HasValue || exchangeRateApplied.Value <= 0m)
                {
                    exchangeRateApplied = Math.Round(liveRate, 6, MidpointRounding.AwayFromZero);
                    if (matchedProduct is not null && reqItem.UnitPrice == matchedProduct.BasePrice)
                    {
                        effectiveUnitPrice = exchangeRateService.ConvertUsingSnapshot(
                            matchedProduct.BasePrice, sourceCurrency, targetCurrency, fxSnapshot, roundToTargetDecimals: true);
                    }
                }
            }
            else if (string.Equals(sourceCurrency, targetCurrency, StringComparison.OrdinalIgnoreCase))
            {
                exchangeRateApplied ??= 1m;
            }

            // Convert production cost snapshot from product currency into invoice currency so gross profit math is always same-currency
            decimal? convertedProductionCost = matchedProduct?.ProductionCost;
            if (matchedProduct?.ProductionCost.HasValue == true)
            {
                var prodCurrency = CurrencyCatalog.Normalize(matchedProduct.Currency);
                if (!string.Equals(prodCurrency, targetCurrency, StringComparison.OrdinalIgnoreCase) &&
                    fxSnapshot is not null &&
                    exchangeRateService is not null)
                {
                    convertedProductionCost = exchangeRateService.ConvertUsingSnapshot(
                        matchedProduct.ProductionCost.Value, prodCurrency, targetCurrency, fxSnapshot, roundToTargetDecimals: true);
                }
            }

            var gross = Math.Round(reqItem.Quantity * effectiveUnitPrice, decimals, MidpointRounding.AwayFromZero);
            var itemDiscountPercent = rules.Financials.AllowItemDiscount ? Math.Clamp(reqItem.DiscountAmount, 0m, 100m) : 0m;
            var itemDiscountValue = Math.Round(gross * (itemDiscountPercent / 100m), decimals, MidpointRounding.AwayFromZero);
            var netBeforeTax = Math.Max(0m, gross - itemDiscountValue);
            var effectiveTaxRate = rules.Financials.EnableTax
                ? (reqItem.TaxRate >= 0m ? reqItem.TaxRate : rules.Financials.DefaultTaxRate)
                : 0m;

            decimal itemTax;
            decimal lineTotal;
            if (effectiveTaxRate <= 0m)
            {
                itemTax = 0m;
                lineTotal = netBeforeTax;
            }
            else if (isInclusiveTax)
            {
                itemTax = Math.Round(netBeforeTax - (netBeforeTax / (1m + effectiveTaxRate / 100m)), decimals, MidpointRounding.AwayFromZero);
                lineTotal = netBeforeTax;
            }
            else
            {
                itemTax = Math.Round(netBeforeTax * (effectiveTaxRate / 100m), decimals, MidpointRounding.AwayFromZero);
                lineTotal = netBeforeTax + itemTax;
            }

            subtotal += netBeforeTax;
            totalTax += itemTax;

            items.Add(new InvoiceItem
            {
                ProductId = matchedProduct?.Id,
                SortOrder = i + 1,
                ProductCodeSnapshot = !string.IsNullOrWhiteSpace(reqItem.ProductCode)
                    ? reqItem.ProductCode.Trim()
                    : matchedProduct?.ProductCode ?? $"ITEM-{i + 1}",
                ProductNameSnapshot = !string.IsNullOrWhiteSpace(reqItem.ProductName)
                    ? reqItem.ProductName.Trim()
                    : matchedProduct?.Name ?? "Item",
                DescriptionSnapshot = reqItem.Description ?? matchedProduct?.Description,
                UnitOfMeasurementSnapshot = !string.IsNullOrWhiteSpace(reqItem.UnitOfMeasurement)
                    ? reqItem.UnitOfMeasurement.Trim()
                    : matchedProduct?.UnitOfMeasurement ?? "pcs",
                Quantity = reqItem.Quantity,
                UnitPrice = Math.Round(effectiveUnitPrice, decimals, MidpointRounding.AwayFromZero),
                SourceCurrency = sourceCurrency,
                SourceUnitPrice = sourceUnitPrice,
                ExchangeRateApplied = exchangeRateApplied,
                ProductionCostSnapshot = convertedProductionCost,
                DiscountAmount = itemDiscountPercent,
                TaxRate = effectiveTaxRate,
                LineTotal = lineTotal,
                IsActive = true
            });
        }

        var invoiceDiscount = rules.Financials.AllowInvoiceDiscount
            ? Math.Min(subtotal, Math.Max(0m, request.DiscountAmount))
            : 0m;

        var totalAmount = isInclusiveTax
            ? Math.Max(0m, subtotal - invoiceDiscount)
            : Math.Max(0m, subtotal - invoiceDiscount + totalTax);

        return (
            items,
            Math.Round(subtotal, decimals, MidpointRounding.AwayFromZero),
            Math.Round(invoiceDiscount, decimals, MidpointRounding.AwayFromZero),
            Math.Round(totalTax, decimals, MidpointRounding.AwayFromZero),
            Math.Round(totalAmount, decimals, MidpointRounding.AwayFromZero));
    }

    private static string SerializeCustomFields(Dictionary<string, string>? values, IReadOnlyList<CustomFieldDefinitionDto> defs)
    {
        var result = new Dictionary<string, string>();
        foreach (var def in defs)
        {
            if (values is not null && values.TryGetValue(def.Key, out var v) && !string.IsNullOrWhiteSpace(v))
                result[def.Key] = v.Trim();
            else if (!string.IsNullOrWhiteSpace(def.DefaultValue))
                result[def.Key] = def.DefaultValue;
        }

        if (values is not null)
        {
            foreach (var kv in values)
            {
                if (!result.ContainsKey(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
                    result[kv.Key] = kv.Value.Trim();
            }
        }

        return JsonSerializer.Serialize(result, JsonOpts);
    }

    private static string BuildCustomerSnapshot(Customer c) => JsonSerializer.Serialize(new
    {
        id = c.Id,
        customerCode = c.CustomerCode,
        fullName = c.FullName,
        email = c.Email,
        phoneNumber = c.PhoneNumber,
        address = c.Address,
        taxId = c.TaxId,
        otherInformation = DeserializeDict(c.OtherInformationJson)
    }, JsonOpts);

    private static string BuildTemplateSnapshot(InvoiceTemplate t, TemplateRulesDto rules) => JsonSerializer.Serialize(new
    {
        id = t.Id,
        name = t.Name,
        pageSizePreset = t.PageSizePreset.ToString(),
        pageWidthMm = t.PageWidthMm,
        pageHeightMm = t.PageHeightMm,
        orientation = t.Orientation.ToString(),
        margins = ParseJsonElement(t.MarginsJson),
        layoutSchema = ParseJsonElement(t.LayoutSchemaJson),
        rules
    }, JsonOpts);

    private static Dictionary<string, string> DeserializeDict(string json)
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOpts) ?? []; }
        catch { return []; }
    }

    private static JsonElement ParseJsonElement(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            return doc.RootElement.Clone();
        }
        catch
        {
            using var doc = JsonDocument.Parse("{}");
            return doc.RootElement.Clone();
        }
    }

    private static InvoiceSummaryDto MapToSummary(Invoice i) => new(
        i.Id,
        i.TemplateId,
        i.Template?.Name ?? string.Empty,
        i.CustomerId,
        i.Customer?.CustomerCode ?? string.Empty,
        i.Customer?.FullName ?? string.Empty,
        i.InvoiceNumber,
        i.Status,
        i.IssueDate,
        i.DueDate,
        i.Currency,
        i.ExchangeRateTimestampUtc,
        i.Subtotal,
        i.DiscountAmount,
        i.TaxAmount,
        i.TotalAmount,
        i.PaidAmount,
        i.PaidAt,
        i.IsActive,
        i.CreatedAt,
        i.UpdatedAt);

    private static InvoiceDetailDto MapToDetail(Invoice i) => new(
        i.Id,
        i.TemplateId,
        i.Template?.Name ?? string.Empty,
        i.CustomerId,
        i.InvoiceNumber,
        i.Status,
        i.IssueDate,
        i.DueDate,
        i.Currency,
        i.ExchangeRateTimestampUtc,
        i.Subtotal,
        i.DiscountAmount,
        i.TaxAmount,
        i.TotalAmount,
        i.PaidAmount,
        i.PaidAt,
        i.Notes,
        i.Terms,
        DeserializeDict(i.CustomFieldsJson),
        ParseJsonElement(i.CustomerSnapshotJson),
        ParseJsonElement(i.TemplateSnapshotJson),
        i.Items.OrderBy(x => x.SortOrder).Select(x => new InvoiceItemDto(
            x.Id,
            x.ProductId,
            x.SortOrder,
            x.ProductCodeSnapshot,
            x.ProductNameSnapshot,
            x.DescriptionSnapshot,
            x.UnitOfMeasurementSnapshot,
            x.Quantity,
            x.UnitPrice,
            x.ProductionCostSnapshot,
            x.DiscountAmount,
            x.TaxRate,
            x.LineTotal,
            x.SourceCurrency,
            x.SourceUnitPrice,
            x.ExchangeRateApplied)).ToList(),
        !string.IsNullOrWhiteSpace(i.PdfBlobPath),
        i.PdfRevision,
        i.IsActive,
        i.CreatedAt,
        i.CreatedBy,
        i.UpdatedAt,
        i.UpdatedBy);
}

