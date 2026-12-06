using Microsoft.EntityFrameworkCore;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.DTOs.Dashboard;
using SuccessInvoice.Infrastructure.Data;

namespace SuccessInvoice.Services.Interfaces;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(
        Guid userId,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? targetCurrency = null,
        bool refreshRates = false,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MonthlyRevenuePointDto>> GetRevenueTrendAsync(
        Guid userId,
        int months,
        string? targetCurrency = null,
        bool refreshRates = false,
        CancellationToken cancellationToken = default);

    Task<TopEntitiesDto> GetTopEntitiesAsync(
        Guid userId,
        string? targetCurrency = null,
        bool refreshRates = false,
        CancellationToken cancellationToken = default);
}

public sealed class DashboardService(
    ApplicationDbContext db,
    IQuotaService quotaService,
    IExchangeRateService exchangeRateService) : IDashboardService
{
    private async Task<string> ResolveTargetCurrencyAsync(
        Guid userId,
        IEnumerable<string?> invoiceCurrencies,
        string? requestedCurrency,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(requestedCurrency))
            return CurrencyCatalog.Normalize(requestedCurrency);

        var userDefault = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.DefaultCurrency)
            .FirstOrDefaultAsync(cancellationToken);

        var mostFrequent = invoiceCurrencies
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => CurrencyCatalog.Normalize(c))
            .GroupBy(c => c, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(mostFrequent))
            return mostFrequent;

        return CurrencyCatalog.Normalize(userDefault);
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(
        Guid userId,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? targetCurrency = null,
        bool refreshRates = false,
        CancellationToken cancellationToken = default)
    {
        var invoiceQuery = db.Invoices
            .AsNoTracking()
            .Include(i => i.Items)
            .Where(i => i.UserId == userId && i.IsActive);

        if (fromDate.HasValue)
            invoiceQuery = invoiceQuery.Where(i => i.IssueDate >= fromDate.Value);
        if (toDate.HasValue)
            invoiceQuery = invoiceQuery.Where(i => i.IssueDate <= toDate.Value);

        var invoices = await invoiceQuery.OrderByDescending(i => i.CreatedAt).ToListAsync(cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var primaryCurrency = await ResolveTargetCurrencyAsync(userId, invoices.Select(i => i.Currency), targetCurrency, cancellationToken);

        var snapshot = await exchangeRateService.GetRatesAsync("USD", refreshRates, cancellationToken);

        decimal Convert(decimal amount, string? fromCurrency) =>
            exchangeRateService.ConvertUsingSnapshot(amount, fromCurrency ?? "USD", primaryCurrency, snapshot, roundToTargetDecimals: false);

        var activeNonCancelled = invoices.Where(i => i.Status != InvoiceStatus.Cancelled).ToList();

        var totalBilled = activeNonCancelled.Sum(i => Convert(i.TotalAmount, i.Currency));
        var totalPaid = invoices
            .Where(i => i.Status == InvoiceStatus.Paid)
            .Sum(i => Convert(i.PaidAmount > 0 ? i.PaidAmount : i.TotalAmount, i.Currency));
        var outstanding = activeNonCancelled
            .Where(i => i.Status != InvoiceStatus.Paid)
            .Sum(i => Convert(Math.Max(0m, i.TotalAmount - i.PaidAmount), i.Currency));

        var overdueInvoices = activeNonCancelled
            .Where(i => i.Status == InvoiceStatus.Overdue || (i.Status == InvoiceStatus.Sent && i.DueDate < today))
            .ToList();
        var overdueAmount = overdueInvoices.Sum(i => Convert(Math.Max(0m, i.TotalAmount - i.PaidAmount), i.Currency));

        decimal grossProfit = 0m;
        foreach (var inv in invoices.Where(i => i.Status == InvoiceStatus.Paid))
        {
            foreach (var item in inv.Items)
            {
                if (item.ProductionCostSnapshot.HasValue)
                {
                    var gross = item.Quantity * item.UnitPrice;
                    var netRevenue = gross * (1m - Math.Clamp(item.DiscountAmount, 0m, 100m) / 100m);
                    var cost = item.Quantity * item.ProductionCostSnapshot.Value;
                    grossProfit += Convert(netRevenue - cost, inv.Currency);
                }
            }
        }

        var currencyBreakdown = activeNonCancelled
            .GroupBy(i => CurrencyCatalog.Normalize(i.Currency), StringComparer.OrdinalIgnoreCase)
            .Select(g => new CurrencyBreakdownDto(
                g.Key,
                g.Count(),
                CurrencyCatalog.RoundAmount(g.Sum(x => x.TotalAmount), g.Key),
                CurrencyCatalog.RoundAmount(g.Sum(x => Convert(x.TotalAmount, x.Currency)), primaryCurrency)))
            .OrderByDescending(x => x.ConvertedTotalBilled)
            .ToList();

        var totalCustomers = await db.Customers.AsNoTracking().CountAsync(c => c.UserId == userId && c.IsActive, cancellationToken);
        var totalProducts = await db.Products.AsNoTracking().CountAsync(p => p.UserId == userId && p.IsActive, cancellationToken);
        var quota = await quotaService.GetQuotaUsageAsync(userId, cancellationToken);

        return new DashboardSummaryDto(
            CurrencyCatalog.RoundAmount(totalPaid, primaryCurrency),
            CurrencyCatalog.RoundAmount(totalBilled, primaryCurrency),
            CurrencyCatalog.RoundAmount(outstanding, primaryCurrency),
            CurrencyCatalog.RoundAmount(overdueAmount, primaryCurrency),
            CurrencyCatalog.RoundAmount(grossProfit, primaryCurrency),
            invoices.Count,
            invoices.Count(i => i.Status == InvoiceStatus.Draft),
            invoices.Count(i => i.Status == InvoiceStatus.Sent),
            invoices.Count(i => i.Status == InvoiceStatus.Paid),
            overdueInvoices.Count,
            invoices.Count(i => i.Status == InvoiceStatus.Cancelled),
            totalCustomers,
            totalProducts,
            quota.TemplatesUsed,
            quota.MaxTemplates,
            primaryCurrency,
            snapshot.FetchedAtUtc,
            snapshot.IsFallback,
            currencyBreakdown);
    }

    public async Task<IReadOnlyList<MonthlyRevenuePointDto>> GetRevenueTrendAsync(
        Guid userId,
        int months,
        string? targetCurrency = null,
        bool refreshRates = false,
        CancellationToken cancellationToken = default)
    {
        var clampedMonths = Math.Clamp(months, 3, 24);
        var now = DateTime.UtcNow;
        var startMonth = new DateOnly(now.Year, now.Month, 1).AddMonths(-(clampedMonths - 1));

        var invoices = await db.Invoices
            .AsNoTracking()
            .Where(i => i.UserId == userId && i.IsActive && i.Status != InvoiceStatus.Cancelled && i.IssueDate >= startMonth)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new { i.IssueDate, i.TotalAmount, i.PaidAmount, i.Status, i.Currency })
            .ToListAsync(cancellationToken);

        var primaryCurrency = await ResolveTargetCurrencyAsync(userId, invoices.Select(i => i.Currency), targetCurrency, cancellationToken);
        var snapshot = await exchangeRateService.GetRatesAsync("USD", refreshRates, cancellationToken);

        decimal Convert(decimal amount, string? fromCurrency) =>
            exchangeRateService.ConvertUsingSnapshot(amount, fromCurrency ?? "USD", primaryCurrency, snapshot, roundToTargetDecimals: false);

        var result = new List<MonthlyRevenuePointDto>();
        for (var i = 0; i < clampedMonths; i++)
        {
            var m = startMonth.AddMonths(i);
            var key = m.ToString("yyyy-MM");
            var inMonth = invoices.Where(x => x.IssueDate.Year == m.Year && x.IssueDate.Month == m.Month).ToList();

            var billed = inMonth.Sum(x => Convert(x.TotalAmount, x.Currency));
            var paid = inMonth
                .Where(x => x.Status == InvoiceStatus.Paid)
                .Sum(x => Convert(x.PaidAmount > 0 ? x.PaidAmount : x.TotalAmount, x.Currency));

            result.Add(new MonthlyRevenuePointDto(
                key,
                CurrencyCatalog.RoundAmount(billed, primaryCurrency),
                CurrencyCatalog.RoundAmount(paid, primaryCurrency),
                inMonth.Count));
        }

        return result;
    }

    public async Task<TopEntitiesDto> GetTopEntitiesAsync(
        Guid userId,
        string? targetCurrency = null,
        bool refreshRates = false,
        CancellationToken cancellationToken = default)
    {
        var invoices = await db.Invoices
            .AsNoTracking()
            .Include(i => i.Customer)
            .Include(i => i.Items)
            .Where(i => i.UserId == userId && i.IsActive && i.Status != InvoiceStatus.Cancelled)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);

        var primaryCurrency = await ResolveTargetCurrencyAsync(userId, invoices.Select(i => i.Currency), targetCurrency, cancellationToken);
        var snapshot = await exchangeRateService.GetRatesAsync("USD", refreshRates, cancellationToken);

        decimal Convert(decimal amount, string? fromCurrency) =>
            exchangeRateService.ConvertUsingSnapshot(amount, fromCurrency ?? "USD", primaryCurrency, snapshot, roundToTargetDecimals: false);

        var topCustomers = invoices
            .GroupBy(i => new { i.CustomerId, Code = i.Customer?.CustomerCode ?? "-", Name = i.Customer?.FullName ?? "Unknown" })
            .Select(g => new TopCustomerDto(
                g.Key.CustomerId,
                g.Key.Code,
                g.Key.Name,
                CurrencyCatalog.RoundAmount(g.Sum(x => Convert(x.TotalAmount, x.Currency)), primaryCurrency),
                g.Count()))
            .OrderByDescending(x => x.TotalBilled)
            .Take(5)
            .ToList();

        var topProducts = invoices
            .SelectMany(i => i.Items.Select(item => new { item, i.Currency }))
            .GroupBy(x => new { x.item.ProductId, x.item.ProductCodeSnapshot, x.item.ProductNameSnapshot })
            .Select(g => new TopProductDto(
                g.Key.ProductId,
                g.Key.ProductCodeSnapshot,
                g.Key.ProductNameSnapshot,
                Math.Round(g.Sum(x => x.item.Quantity), 2, MidpointRounding.AwayFromZero),
                CurrencyCatalog.RoundAmount(g.Sum(x => Convert(x.item.LineTotal, x.Currency)), primaryCurrency)))
            .OrderByDescending(x => x.TotalRevenue)
            .Take(5)
            .ToList();

        return new TopEntitiesDto(topCustomers, topProducts);
    }
}
