using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.Domain.Exceptions;
using SuccessInvoice.DTOs.Auth;
using SuccessInvoice.Infrastructure.Data;

namespace SuccessInvoice.Services.Interfaces;

public interface IQuotaService
{
    Task EnsureDefaultSubscriptionAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<QuotaUsageDto> GetQuotaUsageAsync(Guid userId, CancellationToken cancellationToken = default);
    Task EnsureCanCreateTemplateAsync(Guid userId, CancellationToken cancellationToken = default);
    Task EnsureCanCreateInvoiceAsync(Guid userId, CancellationToken cancellationToken = default);
}

public sealed class QuotaService(
    ApplicationDbContext db,
    IOptions<QuotaSettings> quotaOptions) : IQuotaService
{
    private readonly QuotaSettings _quotaSettings = quotaOptions.Value;

    public async Task EnsureDefaultSubscriptionAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var existing = await db.UserSubscriptions
            .AnyAsync(s => s.UserId == userId && s.IsActive && s.Status == SubscriptionStatus.Active, cancellationToken);

        if (existing) return;

        var defaultPlan = await db.SubscriptionPlans
            .FirstOrDefaultAsync(p => p.Code == _quotaSettings.DefaultPlanCode && p.IsActive, cancellationToken);

        if (defaultPlan is null)
        {
            defaultPlan = new SubscriptionPlan
            {
                Code = _quotaSettings.DefaultPlanCode,
                Name = _quotaSettings.DefaultPlanName,
                MaxInvoiceTemplates = _quotaSettings.DefaultMaxInvoiceTemplates,
                MaxMonthlyInvoices = _quotaSettings.DefaultMaxMonthlyInvoices,
                MonthlyPrice = 0m,
                Currency = "USD",
                IsActive = true
            };
            db.SubscriptionPlans.Add(defaultPlan);
            await db.SaveChangesAsync(cancellationToken);
        }

        db.UserSubscriptions.Add(new UserSubscription
        {
            UserId = userId,
            PlanId = defaultPlan.Id,
            Status = SubscriptionStatus.Active,
            StartsAt = DateTime.UtcNow,
            IsActive = true
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<QuotaUsageDto> GetQuotaUsageAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var subscription = await db.UserSubscriptions
            .Include(s => s.Plan)
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.IsActive && s.Status == SubscriptionStatus.Active)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var planCode = subscription?.Plan.Code ?? _quotaSettings.DefaultPlanCode;
        var planName = subscription?.Plan.Name ?? _quotaSettings.DefaultPlanName;
        var maxTemplates = subscription?.EffectiveTemplateLimit ?? _quotaSettings.DefaultMaxInvoiceTemplates;
        var maxMonthlyInvoices = subscription is not null
            ? subscription.EffectiveMonthlyInvoiceLimit
            : _quotaSettings.DefaultMaxMonthlyInvoices;

        var templatesUsed = await db.InvoiceTemplates
            .IgnoreQueryFilters()
            .CountAsync(t => t.UserId == userId && t.IsActive, cancellationToken);

        var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var monthlyInvoicesUsed = await db.Invoices
            .IgnoreQueryFilters()
            .CountAsync(i => i.UserId == userId && i.IsActive && i.CreatedAt >= monthStart, cancellationToken);

        return new QuotaUsageDto(
            planCode,
            planName,
            templatesUsed,
            maxTemplates,
            monthlyInvoicesUsed,
            maxMonthlyInvoices);
    }

    public async Task EnsureCanCreateTemplateAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var usage = await GetQuotaUsageAsync(userId, cancellationToken);
        if (usage.TemplatesUsed >= usage.MaxTemplates)
        {
            throw new QuotaExceededException(
                $"You have reached the maximum of {usage.MaxTemplates} invoice templates allowed on the {usage.PlanName}.",
                new
                {
                    resource = "invoice_template",
                    used = usage.TemplatesUsed,
                    limit = usage.MaxTemplates,
                    plan_code = usage.PlanCode
                });
        }
    }

    public async Task EnsureCanCreateInvoiceAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var usage = await GetQuotaUsageAsync(userId, cancellationToken);
        if (usage.MaxMonthlyInvoices.HasValue && usage.MonthlyInvoicesUsed >= usage.MaxMonthlyInvoices.Value)
        {
            throw new QuotaExceededException(
                $"You have reached the monthly limit of {usage.MaxMonthlyInvoices.Value} invoices on the {usage.PlanName}.",
                new
                {
                    resource = "monthly_invoice",
                    used = usage.MonthlyInvoicesUsed,
                    limit = usage.MaxMonthlyInvoices.Value,
                    plan_code = usage.PlanCode
                });
        }
    }
}

