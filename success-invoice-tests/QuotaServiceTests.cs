using Microsoft.Extensions.Options;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.Domain.Exceptions;
using SuccessInvoice.Services.Interfaces;
using Xunit;

namespace SuccessInvoice.Tests;

public sealed class QuotaServiceTests
{
    [Fact]
    public async Task EnsureCanCreateTemplateAsync_AllowsUpToTwoAndBlocksThird()
    {
        var userId = Guid.NewGuid();
        var fakeUser = new FakeCurrentUserService { UserId = userId };
        await using var db = TestDbHelper.CreateDbContext(fakeUser);

        var quotaOptions = Options.Create(new QuotaSettings
        {
            DefaultPlanCode = "FREE",
            DefaultPlanName = "Free Plan",
            DefaultMaxInvoiceTemplates = 2
        });

        var quotaService = new QuotaService(db, quotaOptions);
        await quotaService.EnsureDefaultSubscriptionAsync(userId);

        // 0 templates -> allowed
        await quotaService.EnsureCanCreateTemplateAsync(userId);

        db.InvoiceTemplates.Add(new InvoiceTemplate { UserId = userId, Name = "Template 1", IsActive = true });
        db.InvoiceTemplates.Add(new InvoiceTemplate { UserId = userId, Name = "Template 2", IsActive = true });
        await db.SaveChangesAsync();

        // 2 templates -> 3rd should throw QuotaExceededException
        await Assert.ThrowsAsync<QuotaExceededException>(() => quotaService.EnsureCanCreateTemplateAsync(userId));

        // Soft-delete 1 template -> frees slot
        var first = db.InvoiceTemplates.First();
        first.IsActive = false;
        await db.SaveChangesAsync();

        await quotaService.EnsureCanCreateTemplateAsync(userId);
    }

    [Fact]
    public async Task EnsureCanCreateTemplateAsync_RespectsAdminLimitOverride()
    {
        var userId = Guid.NewGuid();
        var fakeUser = new FakeCurrentUserService { UserId = userId };
        await using var db = TestDbHelper.CreateDbContext(fakeUser);

        var plan = new SubscriptionPlan { Code = "FREE", Name = "Free", MaxInvoiceTemplates = 2, IsActive = true };
        db.SubscriptionPlans.Add(plan);
        db.UserSubscriptions.Add(new UserSubscription
        {
            UserId = userId,
            PlanId = plan.Id,
            Status = SubscriptionStatus.Active,
            TemplateLimitOverride = 5,
            IsActive = true
        });
        db.InvoiceTemplates.Add(new InvoiceTemplate { UserId = userId, Name = "T1", IsActive = true });
        db.InvoiceTemplates.Add(new InvoiceTemplate { UserId = userId, Name = "T2", IsActive = true });
        await db.SaveChangesAsync();

        var quotaService = new QuotaService(db, Options.Create(new QuotaSettings()));
        var usage = await quotaService.GetQuotaUsageAsync(userId);

        Assert.Equal(2, usage.TemplatesUsed);
        Assert.Equal(5, usage.MaxTemplates);
        await quotaService.EnsureCanCreateTemplateAsync(userId);
    }
}

