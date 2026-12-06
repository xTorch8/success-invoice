using System.Text.Json;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.DTOs.Common;

namespace SuccessInvoice.DTOs.Templates;

public sealed class TemplateQueryRequest : PagedQueryRequest
{
    public PageSizePreset? PageSizePreset { get; set; }
    public bool? IsDefault { get; set; }
}

public sealed record PageMarginsDto(
    decimal Top = 12m,
    decimal Right = 12m,
    decimal Bottom = 12m,
    decimal Left = 12m);

public sealed record NumberingRuleDto(
    string Pattern = "INV/{YYYY}/{MM}/{SEQ:4}",
    int SequenceStart = 1,
    int SequenceStep = 1,
    SequenceResetFrequency ResetFrequency = SequenceResetFrequency.Monthly,
    bool AllowManualOverride = false);

public sealed record FinancialRuleDto(
    string Currency = "USD",
    int DefaultDueDays = 14,
    bool EnableTax = true,
    decimal DefaultTaxRate = 0m,
    string TaxMode = "exclusive",
    bool AllowItemDiscount = true,
    bool AllowInvoiceDiscount = true);

public sealed record ValidationRuleDto(
    bool RequireCustomerEmail = false,
    bool RequireCustomerAddress = false,
    bool RequireNotes = false,
    bool RequireTerms = false);

public sealed record CustomFieldDefinitionDto(
    string Key,
    string Label,
    string Type = "text",
    bool Required = false,
    string? DefaultValue = null,
    IReadOnlyList<string>? Options = null);

public sealed record TemplateDefaultsDto(
    string? Notes = null,
    string? Terms = null,
    string? PaymentInstructions = null);

public sealed record TemplateRulesDto(
    NumberingRuleDto Numbering,
    FinancialRuleDto Financials,
    ValidationRuleDto Validation,
    IReadOnlyList<CustomFieldDefinitionDto> CustomFields,
    TemplateDefaultsDto Defaults);

public sealed record InvoiceTemplateRequest(
    string Name,
    string? Description,
    bool IsDefault,
    PageSizePreset PageSizePreset,
    decimal? PageWidthMm,
    decimal? PageHeightMm,
    PageOrientation Orientation,
    PageMarginsDto? Margins,
    JsonElement LayoutSchema,
    TemplateRulesDto Rules);

public sealed record InvoiceTemplateDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsDefault,
    PageSizePreset PageSizePreset,
    decimal PageWidthMm,
    decimal PageHeightMm,
    PageOrientation Orientation,
    PageMarginsDto Margins,
    string? LogoAssetUrl,
    JsonElement LayoutSchema,
    TemplateRulesDto Rules,
    int NextSequenceNumber,
    bool IsActive,
    DateTime CreatedAt,
    Guid? CreatedBy,
    DateTime UpdatedAt,
    Guid? UpdatedBy);

public sealed record TemplateListResponse(
    PagedResult<InvoiceTemplateDto> Templates,
    int TemplatesUsed,
    int MaxTemplates);

public sealed record PreviewNumberRequest(
    NumberingRuleDto Numbering,
    int? SampleSequence,
    string? SampleCustomerCode,
    DateOnly? SampleDate);

public sealed record PreviewNumberResponse(
    string PreviewNumber,
    bool IsValid,
    string? ValidationMessage);

public sealed record TemplateAssetUploadResponse(
    string AssetId,
    string BlobPath,
    string AssetUrl,
    string ContentType,
    long SizeBytes);

