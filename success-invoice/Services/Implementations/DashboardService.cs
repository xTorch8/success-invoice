using Microsoft.EntityFrameworkCore;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.DTOs.Dashboard;
using SuccessInvoice.Infrastructure.Data;
using SuccessInvoice.Services.Interfaces;

namespace SuccessInvoice.Services.Interfaces;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(Guid userId, DateOnly? fromDate, DateOnly? toDate, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MonthlyRevenuePointDto>> GetRevenueTrendAsync(Guid userId, int months, CancellationToken cancellationToken = default);
    Task<TopEntitiesDto> GetTopEntitiesAsync(Guid userId, CancellationToken cancellationToken = default);
}

public sealed class DashboardService(
    ApplicationDbContext db,
    IQuotaService quotaService) : IDashboardService
{
    public async Task<DashboardSummaryDto> GetSummaryAsync(
        Guid userId,
        DateOnly? fromDate,
        DateOnly? toDate,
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

        var invoices = await invoiceQuery.ToListAsync(cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var activeNonCancelled = invoices.Where(i => i.Status != InvoiceStatus.Cancelled).ToList();
        var totalBilled = activeNonCancelled.Sum(i => i.TotalAmount);
        var totalPaid = invoices.Where(i => i.Status == InvoiceStatus.Paid).Sum(i => i.PaidAmount > 0 ? i.PaidAmount : i.TotalAmount);
        var outstanding = activeNonCancelled
            .Where(i => i.Status != InvoiceStatus.Paid)
            .Sum(i => Math.Max(0m, i.TotalAmount - i.PaidAmount));

        var overdueInvoices = activeNonCancelled
            .Where(i => i.Status == InvoiceStatus.Overdue || (i.Status == InvoiceStatus.Sent && i.DueDate < today))
            .ToList();
        var overdueAmount = overdueInvoices.Sum(i => Math.Max(0m, i.TotalAmount - i.PaidAmount));

        decimal grossProfit = 0m;
        foreach (var inv in invoices.Where(i => i.Status == InvoiceStatus.Paid))
        {
            foreach (var item in inv.Items)
            {
                if (item.ProductionCostSnapshot.HasValue)
                {
                    var revenue = item.Quantity * item.UnitPrice - item.DiscountAmount;
                    var cost = item.Quantity * item.ProductionCostSnapshot.Value;
                    grossProfit += revenue - cost;
                }
            }
        }

        var totalCustomers = await db.Customers.AsNoTracking().CountAsync(c => c.UserId == userId && c.IsActive, cancellationToken);
        var totalProducts = await db.Products.AsNoTracking().CountAsync(p => p.UserId == userId && p.IsActive, cancellationToken);
        var quota = await quotaService.GetQuotaUsageAsync(userId, cancellationToken);

        var primaryCurrency = invoices.FirstOrDefault()?.Currency ?? "USD";

        return new DashboardSummaryDto(
            Math.Round(totalPaid, 2),
            Math.Round(totalBilled, 2),
            Math.Round(outstanding, 2),
            Math.Round(overdueAmount, 2),
            Math.Round(grossProfit, 2),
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
            primaryCurrency);
    }

    public async Task<IReadOnlyList<MonthlyRevenuePointDto>> GetRevenueTrendAsync(
        Guid userId,
        int months,
        CancellationToken cancellationToken = default)
    {
        var clampedMonths = Math.Clamp(months, 3, 24);
        var now = DateTime.UtcNow;
        var startMonth = new DateOnly(now.Year, now.Month, 1).AddMonths(-(clampedMonths - 1));

        var invoices = await db.Invoices
            .AsNoTracking()
            .Where(i => i.UserId == userId && i.IsActive && i.Status != InvoiceStatus.Cancelled && i.IssueDate >= startMonth)
            .Select(i => new { i.IssueDate, i.TotalAmount, i.PaidAmount, i.Status })
            .ToListAsync(cancellationToken);

        var result = new List<MonthlyRevenuePointDto>();
        for (var i = 0; i < clampedMonths; i++)
        {
            var m = startMonth.AddMonths(i);
            var key = m.ToString("yyyy-MM");
            var inMonth = invoices.Where(x => x.IssueDate.Year == m.Year && x.IssueDate.Month == m.Month).ToList();

            var billed = inMonth.Sum(x => x.TotalAmount);
            var paid = inMonth.Where(x => x.Status == InvoiceStatus.Paid).Sum(x => x.PaidAmount > 0 ? x.PaidAmount : x.TotalAmount);
            result.Add(new MonthlyRevenuePointDto(key, Math.Round(billed, 2), Math.Round(paid, 2), inMonth.Count));
        }

        return result;
    }

    public async Task<TopEntitiesDto> GetTopEntitiesAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var invoices = await db.Invoices
            .AsNoTracking()
            .Include(i => i.Customer)
            .Include(i => i.Items)
            .Where(i => i.UserId == userId && i.IsActive && i.Status != InvoiceStatus.Cancelled)
            .ToListAsync(cancellationToken);

        var topCustomers = invoices
            .GroupBy(i => new { i.CustomerId, Code = i.Customer?.CustomerCode ?? "-", Name = i.Customer?.FullName ?? "Unknown" })
            .Select(g => new TopCustomerDto(
                g.Key.CustomerId,
                g.Key.Code,
                g.Key.Name,
                Math.Round(g.Sum(x => x.TotalAmount), 2),
                g.Count()))
            .OrderByDescending(x => x.TotalBilled)
            .Take(5)
            .ToList();

        var topProducts = invoices
            .SelectMany(i => i.Items)
            .GroupBy(item => new { item.ProductId, item.ProductCodeSnapshot, item.ProductNameSnapshot })
            .Select(g => new TopProductDto(
                g.Key.ProductId,
                g.Key.ProductCodeSnapshot,
                g.Key.ProductNameSnapshot,
                Math.Round(g.Sum(x => x.Quantity), 2),
                Math.Round(g.Sum(x => x.LineTotal), 2)))
            .OrderByDescending(x => x.TotalRevenue)
            .Take(5)
            .ToList();

        return new TopEntitiesDto(topCustomers, topProducts);
    }
}

