using System.Text.Json;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.DTOs.Common;

namespace SuccessInvoice.DTOs.Invoices;

public sealed class InvoiceQueryRequest : PagedQueryRequest
{
    public InvoiceStatus? Status { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid? TemplateId { get; set; }
    public DateOnly? IssueFrom { get; set; }
    public DateOnly? IssueTo { get; set; }
    public DateOnly? DueFrom { get; set; }
    public DateOnly? DueTo { get; set; }
}

public sealed record InvoiceItemRequest(
    Guid? ProductId,
    string ProductCode,
    string ProductName,
    string? Description,
    string UnitOfMeasurement,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal TaxRate,
    string? SourceCurrency = null,
    decimal? SourceUnitPrice = null,
    decimal? ExchangeRateApplied = null);

public sealed record InvoiceRequest(
    Guid TemplateId,
    Guid CustomerId,
    string? ManualInvoiceNumber,
    DateOnly IssueDate,
    DateOnly? DueDate,
    decimal DiscountAmount,
    string? Notes,
    string? Terms,
    Dictionary<string, string>? CustomFields,
    IReadOnlyList<InvoiceItemRequest> Items,
    string? Currency = null);

public sealed record UpdateInvoiceStatusRequest(
    InvoiceStatus Status,
    decimal? PaidAmount,
    DateTime? PaidAt);

public sealed record InvoiceItemDto(
    Guid Id,
    Guid? ProductId,
    int SortOrder,
    string ProductCode,
    string ProductName,
    string? Description,
    string UnitOfMeasurement,
    decimal Quantity,
    decimal UnitPrice,
    decimal? ProductionCostSnapshot,
    decimal DiscountAmount,
    decimal TaxRate,
    decimal LineTotal,
    string? SourceCurrency = null,
    decimal? SourceUnitPrice = null,
    decimal? ExchangeRateApplied = null);

public sealed record InvoiceSummaryDto(
    Guid Id,
    Guid TemplateId,
    string TemplateName,
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    string InvoiceNumber,
    InvoiceStatus Status,
    DateOnly IssueDate,
    DateOnly DueDate,
    string Currency,
    DateTime? ExchangeRateTimestampUtc,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    decimal PaidAmount,
    DateTime? PaidAt,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record InvoiceDetailDto(
    Guid Id,
    Guid TemplateId,
    string TemplateName,
    Guid CustomerId,
    string InvoiceNumber,
    InvoiceStatus Status,
    DateOnly IssueDate,
    DateOnly DueDate,
    string Currency,
    DateTime? ExchangeRateTimestampUtc,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    decimal PaidAmount,
    DateTime? PaidAt,
    string? Notes,
    string? Terms,
    Dictionary<string, string> CustomFields,
    JsonElement CustomerSnapshot,
    JsonElement TemplateSnapshot,
    IReadOnlyList<InvoiceItemDto> Items,
    bool HasCachedPdf,
    int PdfRevision,
    bool IsActive,
    DateTime CreatedAt,
    Guid? CreatedBy,
    DateTime UpdatedAt,
    Guid? UpdatedBy);

