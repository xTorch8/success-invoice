namespace SuccessInvoice.DTOs.Dashboard;

public sealed record CurrencyBreakdownDto(
    string Currency,
    int InvoiceCount,
    decimal NativeTotalBilled,
    decimal ConvertedTotalBilled);

public sealed record DashboardSummaryDto(
    decimal TotalRevenuePaid,
    decimal TotalBilled,
    decimal OutstandingBalance,
    decimal OverdueAmount,
    decimal EstimatedGrossProfit,
    int TotalInvoices,
    int DraftInvoices,
    int SentInvoices,
    int PaidInvoices,
    int OverdueInvoices,
    int CancelledInvoices,
    int TotalCustomers,
    int TotalProducts,
    int TemplatesUsed,
    int MaxTemplates,
    string PrimaryCurrency,
    DateTime? ExchangeRatesUpdatedAtUtc = null,
    bool UsedFallbackRates = false,
    IReadOnlyList<CurrencyBreakdownDto>? CurrencyBreakdown = null);

public sealed record MonthlyRevenuePointDto(
    string Month,
    decimal BilledAmount,
    decimal PaidAmount,
    int InvoiceCount);

public sealed record TopCustomerDto(
    Guid CustomerId,
    string CustomerCode,
    string FullName,
    decimal TotalBilled,
    int InvoiceCount);

public sealed record TopProductDto(
    Guid? ProductId,
    string ProductCode,
    string ProductName,
    decimal TotalQuantity,
    decimal TotalRevenue);

public sealed record TopEntitiesDto(
    IReadOnlyList<TopCustomerDto> TopCustomers,
    IReadOnlyList<TopProductDto> TopProducts);
