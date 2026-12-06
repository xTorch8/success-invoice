using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Enums;

namespace SuccessInvoice.Infrastructure.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var quotaSettings = scope.ServiceProvider.GetRequiredService<IOptions<QuotaSettings>>().Value;
        var adminSettings = scope.ServiceProvider.GetRequiredService<IOptions<SeedAdminSettings>>().Value;
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        if (db.Database.IsRelational())
        {
            if (!await db.Database.CanConnectAsync(cancellationToken))
            {
                logger.LogWarning(
                    "Database is not reachable yet. Apply migrations manually via: dotnet ef database update --project success-invoice/SuccessInvoice.csproj");
                return;
            }

            var pendingMigrations = await db.Database.GetPendingMigrationsAsync(cancellationToken);
            if (pendingMigrations.Any())
            {
                logger.LogWarning(
                    "Pending EF Core migrations detected ({Migrations}). Skipping automatic migration — run 'dotnet ef database update --project success-invoice/SuccessInvoice.csproj' manually.",
                    string.Join(", ", pendingMigrations));
                return;
            }
        }

        // 1. Seed Roles
        string[] roles = [AppRoles.Admin, AppRoles.User];
        foreach (var roleName in roles)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new ApplicationRole(roleName)
                {
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    IsActive = true
                });
            }
        }

        // 2. Seed Default Subscription Plan (v1.0.0 Free Plan - max 2 templates)
        var freePlan = await db.SubscriptionPlans
            .FirstOrDefaultAsync(p => p.Code == quotaSettings.DefaultPlanCode, cancellationToken);

        if (freePlan is null)
        {
            freePlan = new SubscriptionPlan
            {
                Code = quotaSettings.DefaultPlanCode,
                Name = quotaSettings.DefaultPlanName,
                MaxInvoiceTemplates = quotaSettings.DefaultMaxInvoiceTemplates,
                MaxMonthlyInvoices = quotaSettings.DefaultMaxMonthlyInvoices,
                MonthlyPrice = 0m,
                Currency = "USD",
                IsActive = true
            };
            db.SubscriptionPlans.Add(freePlan);
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Seeded default subscription plan {PlanCode} with MaxInvoiceTemplates={MaxTemplates}",
                freePlan.Code, freePlan.MaxInvoiceTemplates);
        }

        // 3. Seed Admin Account (strictly driven by configuration; never hardcoded)
        if (adminSettings.Enabled &&
            !string.IsNullOrWhiteSpace(adminSettings.Email) &&
            !string.IsNullOrWhiteSpace(adminSettings.Password))
        {
            var adminUser = await userManager.FindByEmailAsync(adminSettings.Email);
            if (adminUser is null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = adminSettings.Email,
                    Email = adminSettings.Email,
                    EmailConfirmed = true,
                    FullName = adminSettings.FullName,
                    JobTitle = adminSettings.JobTitle,
                    CompanyName = "Success Invoice",
                    IsActive = true
                };

                var createResult = await userManager.CreateAsync(adminUser, adminSettings.Password);
                if (createResult.Succeeded)
                {
                    await userManager.AddToRolesAsync(adminUser, [AppRoles.Admin, AppRoles.User]);
                    db.UserSubscriptions.Add(new UserSubscription
                    {
                        UserId = adminUser.Id,
                        PlanId = freePlan.Id,
                        Status = SubscriptionStatus.Active,
                        StartsAt = DateTime.UtcNow,
                        IsActive = true
                    });
                    await db.SaveChangesAsync(cancellationToken);
                    logger.LogInformation("Seeded configured administrator account {Email}", adminUser.Email);
                }
                else
                {
                    logger.LogWarning("Failed to seed admin account: {Errors}",
                        string.Join("; ", createResult.Errors.Select(e => e.Description)));
                }
            }
        }
    }
}

