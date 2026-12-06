using System.Diagnostics;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.Domain.Exceptions;
using SuccessInvoice.DTOs.Admin;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.Infrastructure.Data;
using SuccessInvoice.Infrastructure.Middleware;
using SuccessInvoice.Infrastructure.Storage;
using SuccessInvoice.Repositories.Common;
using SuccessInvoice.Repositories.Interfaces;

namespace SuccessInvoice.Services.Interfaces;

public interface IAdminService
{
    Task<AdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<AdminUserListItemDto>> GetUsersAsync(AdminUserQueryRequest query, CancellationToken cancellationToken = default);
    Task<AdminUserDetailDto> GetUserDetailAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<AdminUserDetailDto> UpdateUserStatusAsync(Guid actorAdminId, Guid targetUserId, UpdateUserStatusRequest request, CancellationToken cancellationToken = default);
    Task<AdminUserDetailDto> UpdateUserQuotaAsync(Guid actorAdminId, Guid targetUserId, UpdateUserQuotaRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQueryRequest query, CancellationToken cancellationToken = default);
    Task<SystemHealthDto> GetSystemHealthAsync(CancellationToken cancellationToken = default);
}

public sealed class AdminService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    IRefreshTokenRepository refreshTokenRepo,
    IBlobStorageService blobStorage,
    IAuditLogService auditLogService,
    IMemoryCache memoryCache,
    IHostEnvironment environment) : IAdminService
{
    private static readonly IReadOnlyDictionary<string, Expression<Func<AuditLog, object>>> AuditSortColumns =
        new Dictionary<string, Expression<Func<AuditLog, object>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["createdAt"] = x => x.CreatedAt,
            ["actorEmail"] = x => x.ActorEmail ?? string.Empty,
            ["action"] = x => x.Action,
            ["entityType"] = x => x.EntityType,
            ["entityId"] = x => x.EntityId ?? string.Empty,
            ["ipAddress"] = x => x.IpAddress ?? string.Empty
        };

    public async Task<AdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var totalUsers = await db.Users.AsNoTracking().CountAsync(cancellationToken);
        var activeUsers = await db.Users.AsNoTracking().CountAsync(u => u.IsActive, cancellationToken);
        var unconfirmedUsers = await db.Users.AsNoTracking().CountAsync(u => !u.EmailConfirmed, cancellationToken);

        var totalCustomers = await db.Customers.IgnoreQueryFilters().AsNoTracking().CountAsync(c => c.IsActive, cancellationToken);
        var totalProducts = await db.Products.IgnoreQueryFilters().AsNoTracking().CountAsync(p => p.IsActive, cancellationToken);
        var totalTemplates = await db.InvoiceTemplates.IgnoreQueryFilters().AsNoTracking().CountAsync(t => t.IsActive, cancellationToken);
        var totalInvoices = await db.Invoices.IgnoreQueryFilters().AsNoTracking().CountAsync(i => i.IsActive, cancellationToken);
        var platformBilled = await db.Invoices.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.IsActive && i.Status != InvoiceStatus.Cancelled)
            .SumAsync(i => (decimal?)i.TotalAmount, cancellationToken) ?? 0m;

        var since = DateTime.UtcNow.AddHours(-24);
        var recentAuditCount = await db.AuditLogs.AsNoTracking().CountAsync(a => a.CreatedAt >= since, cancellationToken);

        return new AdminOverviewDto(
            totalUsers,
            activeUsers,
            totalUsers - activeUsers,
            unconfirmedUsers,
            totalCustomers,
            totalProducts,
            totalTemplates,
            totalInvoices,
            Math.Round(platformBilled, 2),
            recentAuditCount,
            blobStorage.ProviderName,
            environment.EnvironmentName);
    }

    public async Task<PagedResult<AdminUserListItemDto>> GetUsersAsync(AdminUserQueryRequest query, CancellationToken cancellationToken = default)
    {
        query.Normalize();

        var usersQuery = db.Users
            .AsNoTracking()
            .Include(u => u.Subscriptions.Where(s => s.IsActive))
            .ThenInclude(s => s.Plan)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.ToLower();
            usersQuery = usersQuery.Where(u =>
                u.FullName.ToLower().Contains(term) ||
                (u.Email != null && u.Email.ToLower().Contains(term)) ||
                u.JobTitle.ToLower().Contains(term) ||
                (u.CompanyName != null && u.CompanyName.ToLower().Contains(term)));
        }

        if (query.IsActive.HasValue)
            usersQuery = usersQuery.Where(u => u.IsActive == query.IsActive.Value);

        if (query.EmailConfirmed.HasValue)
            usersQuery = usersQuery.Where(u => u.EmailConfirmed == query.EmailConfirmed.Value);

        if (!string.IsNullOrWhiteSpace(query.PlanCode))
        {
            var code = query.PlanCode.Trim().ToUpperInvariant();
            usersQuery = usersQuery.Where(u => u.Subscriptions.Any(s => s.IsActive && s.Plan.Code == code));
        }

        var users = await usersQuery.ToListAsync(cancellationToken);

        // Fetch roles & counts cleanly
        var userIds = users.Select(u => u.Id).ToList();
        var templateCounts = await db.InvoiceTemplates.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.IsActive && userIds.Contains(t.UserId))
            .GroupBy(t => t.UserId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

        var invoiceCounts = await db.Invoices.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.IsActive && userIds.Contains(i.UserId))
            .GroupBy(i => i.UserId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

        var items = new List<AdminUserListItemDto>();
        foreach (var u in users)
        {
            var roles = await userManager.GetRolesAsync(u);
            if (!string.IsNullOrWhiteSpace(query.Role) && !roles.Contains(query.Role, StringComparer.OrdinalIgnoreCase))
                continue;

            var activeSub = u.Subscriptions.FirstOrDefault(s => s.IsActive && s.Status == SubscriptionStatus.Active);
            items.Add(new AdminUserListItemDto(
                u.Id,
                u.FullName,
                u.Email ?? string.Empty,
                u.JobTitle,
                u.CompanyName,
                u.IsActive,
                u.EmailConfirmed,
                roles.ToList(),
                activeSub?.Plan.Code ?? "FREE",
                activeSub?.Plan.Name ?? "Free Plan",
                templateCounts.GetValueOrDefault(u.Id, 0),
                activeSub?.EffectiveTemplateLimit ?? 2,
                invoiceCounts.GetValueOrDefault(u.Id, 0),
                u.LastLoginAt,
                u.CreatedAt,
                u.UpdatedAt));
        }

        var isAsc = string.Equals(query.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var resolvedSort = string.IsNullOrWhiteSpace(query.SortBy) ? "createdAt" : query.SortBy.Trim();

        IEnumerable<AdminUserListItemDto> sorted = resolvedSort.ToLowerInvariant() switch
        {
            "fullname" => isAsc ? items.OrderBy(x => x.FullName) : items.OrderByDescending(x => x.FullName),
            "email" => isAsc ? items.OrderBy(x => x.Email) : items.OrderByDescending(x => x.Email),
            "jobtitle" => isAsc ? items.OrderBy(x => x.JobTitle) : items.OrderByDescending(x => x.JobTitle),
            "isactive" => isAsc ? items.OrderBy(x => x.IsActive) : items.OrderByDescending(x => x.IsActive),
            "emailconfirmed" => isAsc ? items.OrderBy(x => x.EmailConfirmed) : items.OrderByDescending(x => x.EmailConfirmed),
            "planname" => isAsc ? items.OrderBy(x => x.PlanName) : items.OrderByDescending(x => x.PlanName),
            "templatesused" => isAsc ? items.OrderBy(x => x.TemplatesUsed) : items.OrderByDescending(x => x.TemplatesUsed),
            "invoicescount" => isAsc ? items.OrderBy(x => x.InvoicesCount) : items.OrderByDescending(x => x.InvoicesCount),
            "lastloginat" => isAsc ? items.OrderBy(x => x.LastLoginAt) : items.OrderByDescending(x => x.LastLoginAt),
            "updatedat" => isAsc ? items.OrderBy(x => x.UpdatedAt) : items.OrderByDescending(x => x.UpdatedAt),
            _ => isAsc ? items.OrderBy(x => x.CreatedAt) : items.OrderByDescending(x => x.CreatedAt)
        };

        var total = items.Count;
        var pageItems = sorted
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();

        return new PagedResult<AdminUserListItemDto>
        {
            Items = pageItems,
            PageNumber = query.PageNumber,
            PageSize = query.PageSize,
            TotalCount = total,
            SortBy = resolvedSort,
            SortDirection = query.SortDirection ?? "desc"
        };
    }

    public async Task<AdminUserDetailDto> GetUserDetailAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users
            .Include(u => u.Subscriptions.Where(s => s.IsActive))
            .ThenInclude(s => s.Plan)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User not found.", "USER_NOT_FOUND");

        var roles = await userManager.GetRolesAsync(user);
        var activeSub = user.Subscriptions.FirstOrDefault(s => s.IsActive && s.Status == SubscriptionStatus.Active);

        var customersCount = await db.Customers.IgnoreQueryFilters().CountAsync(c => c.UserId == userId && c.IsActive, cancellationToken);
        var productsCount = await db.Products.IgnoreQueryFilters().CountAsync(p => p.UserId == userId && p.IsActive, cancellationToken);
        var templatesCount = await db.InvoiceTemplates.IgnoreQueryFilters().CountAsync(t => t.UserId == userId && t.IsActive, cancellationToken);
        var invoicesCount = await db.Invoices.IgnoreQueryFilters().CountAsync(i => i.UserId == userId && i.IsActive, cancellationToken);

        return new AdminUserDetailDto(
            user.Id,
            user.FullName,
            user.Email ?? string.Empty,
            user.JobTitle,
            user.CompanyName,
            user.IsActive,
            user.EmailConfirmed,
            roles.ToList(),
            activeSub?.Plan.Code ?? "FREE",
            activeSub?.Plan.Name ?? "Free Plan",
            activeSub?.TemplateLimitOverride,
            activeSub?.MonthlyInvoiceLimitOverride,
            activeSub?.EffectiveTemplateLimit ?? 2,
            activeSub?.EffectiveMonthlyInvoiceLimit,
            customersCount,
            productsCount,
            templatesCount,
            invoicesCount,
            user.LastLoginAt,
            user.CreatedAt,
            user.UpdatedAt);
    }

    public async Task<AdminUserDetailDto> UpdateUserStatusAsync(
        Guid actorAdminId,
        Guid targetUserId,
        UpdateUserStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (actorAdminId == targetUserId && !request.IsActive)
        {
            throw new BadRequestException("Administrators cannot deactivate their own account.", "CANNOT_DEACTIVATE_SELF");
        }

        var user = await userManager.FindByIdAsync(targetUserId.ToString())
                   ?? throw new NotFoundException("User not found.", "USER_NOT_FOUND");

        var previous = user.IsActive;
        user.IsActive = request.IsActive;
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedBy = actorAdminId;

        await userManager.UpdateAsync(user);

        // Immediately invalidate active-user cache and revoke tokens on deactivation
        memoryCache.Remove(ActiveUserMiddleware.GetCacheKey(targetUserId));
        if (!request.IsActive)
        {
            await refreshTokenRepo.RevokeAllForUserAsync(targetUserId, cancellationToken);
            await refreshTokenRepo.SaveChangesAsync(cancellationToken);
            await userManager.UpdateSecurityStampAsync(user);
        }

        await auditLogService.LogAsync(
            request.IsActive ? "ADMIN_USER_ACTIVATED" : "ADMIN_USER_DEACTIVATED",
            "ApplicationUser",
            targetUserId.ToString(),
            new { TargetEmail = user.Email, PreviousStatus = previous, NewStatus = request.IsActive, request.Reason },
            cancellationToken: cancellationToken);

        return await GetUserDetailAsync(targetUserId, cancellationToken);
    }

    public async Task<AdminUserDetailDto> UpdateUserQuotaAsync(
        Guid actorAdminId,
        Guid targetUserId,
        UpdateUserQuotaRequest request,
        CancellationToken cancellationToken = default)
    {
        var sub = await db.UserSubscriptions
            .Include(s => s.Plan)
            .FirstOrDefaultAsync(s => s.UserId == targetUserId && s.IsActive && s.Status == SubscriptionStatus.Active, cancellationToken)
            ?? throw new NotFoundException("Active user subscription not found.", "SUBSCRIPTION_NOT_FOUND");

        if (request.TemplateLimitOverride.HasValue && request.TemplateLimitOverride.Value < 1)
            throw new BadRequestException("Template limit override must be at least 1.");

        if (request.MonthlyInvoiceLimitOverride.HasValue && request.MonthlyInvoiceLimitOverride.Value < 1)
            throw new BadRequestException("Monthly invoice limit override must be at least 1.");

        sub.TemplateLimitOverride = request.TemplateLimitOverride;
        sub.MonthlyInvoiceLimitOverride = request.MonthlyInvoiceLimitOverride;
        sub.UpdatedAt = DateTime.UtcNow;
        sub.UpdatedBy = actorAdminId;

        await db.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("ADMIN_QUOTA_UPDATED", "UserSubscription", sub.Id.ToString(),
            new { TargetUserId = targetUserId, request.TemplateLimitOverride, request.MonthlyInvoiceLimitOverride },
            cancellationToken: cancellationToken);

        return await GetUserDetailAsync(targetUserId, cancellationToken);
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogQueryRequest query, CancellationToken cancellationToken = default)
    {
        query.Normalize();

        IQueryable<AuditLog> q = db.AuditLogs.AsNoTracking().Where(a => a.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.ToLower();
            q = q.Where(a =>
                a.Action.ToLower().Contains(term) ||
                a.EntityType.ToLower().Contains(term) ||
                (a.ActorEmail != null && a.ActorEmail.ToLower().Contains(term)) ||
                (a.EntityId != null && a.EntityId.ToLower().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
            q = q.Where(a => a.Action == query.Action);

        if (!string.IsNullOrWhiteSpace(query.EntityType))
            q = q.Where(a => a.EntityType == query.EntityType);

        if (query.ActorUserId.HasValue)
            q = q.Where(a => a.ActorUserId == query.ActorUserId.Value);

        if (query.FromDate.HasValue)
            q = q.Where(a => a.CreatedAt >= query.FromDate.Value);

        if (query.ToDate.HasValue)
            q = q.Where(a => a.CreatedAt <= query.ToDate.Value);

        var resolvedSort = QueryableExtensions.ResolveSortColumn(query.SortBy, AuditSortColumns, "createdAt");
        q = q.ApplySorting(resolvedSort, query.SortDirection, AuditSortColumns, "createdAt");

        return await q.ToPagedResultAsync(query, a => new AuditLogDto(
            a.Id,
            a.ActorUserId,
            a.ActorEmail,
            a.Action,
            a.EntityType,
            a.EntityId,
            a.MetadataJson,
            a.IpAddress,
            a.CorrelationId,
            a.CreatedAt), resolvedSort, cancellationToken);
    }

    public async Task<SystemHealthDto> GetSystemHealthAsync(CancellationToken cancellationToken = default)
    {
        var checks = new List<SystemHealthCheckEntryDto>();

        var dbSw = Stopwatch.StartNew();
        bool dbOk;
        string dbDesc;
        try
        {
            dbOk = await db.Database.CanConnectAsync(cancellationToken);
            dbDesc = dbOk ? "SQL Server connection healthy." : "Unable to connect to SQL Server.";
        }
        catch (Exception ex)
        {
            dbOk = false;
            dbDesc = ex.Message;
        }
        dbSw.Stop();
        checks.Add(new SystemHealthCheckEntryDto("Database", dbOk ? "Healthy" : "Unhealthy", dbDesc, Math.Round(dbSw.Elapsed.TotalMilliseconds, 2)));

        var storageSw = Stopwatch.StartNew();
        var (storageOk, storageDesc) = await blobStorage.CheckHealthAsync(cancellationToken);
        storageSw.Stop();
        checks.Add(new SystemHealthCheckEntryDto($"Storage ({blobStorage.ProviderName})", storageOk ? "Healthy" : "Unhealthy", storageDesc, Math.Round(storageSw.Elapsed.TotalMilliseconds, 2)));

        var overall = checks.All(c => c.Status == "Healthy") ? "Healthy" : "Degraded";
        return new SystemHealthDto(overall, "1.0.0", blobStorage.ProviderName, DateTime.UtcNow, checks);
    }
}

