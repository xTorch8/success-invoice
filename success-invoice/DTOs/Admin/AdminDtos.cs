using SuccessInvoice.DTOs.Common;

namespace SuccessInvoice.DTOs.Admin;

public sealed class AdminUserQueryRequest : PagedQueryRequest
{
    public bool? IsActive { get; set; }
    public bool? EmailConfirmed { get; set; }
    public string? Role { get; set; }
    public string? PlanCode { get; set; }
}

public sealed class AuditLogQueryRequest : PagedQueryRequest
{
    public string? Action { get; set; }
    public string? EntityType { get; set; }
    public Guid? ActorUserId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}

public sealed record AdminOverviewDto(
    int TotalUsers,
    int ActiveUsers,
    int InactiveUsers,
    int UnconfirmedUsers,
    int TotalCustomers,
    int TotalProducts,
    int TotalTemplates,
    int TotalInvoices,
    decimal PlatformTotalBilled,
    int AuditEventsLast24Hours,
    string StorageProvider,
    string EnvironmentName);

public sealed record AdminUserListItemDto(
    Guid Id,
    string FullName,
    string Email,
    string JobTitle,
    string? CompanyName,
    bool IsActive,
    bool EmailConfirmed,
    IReadOnlyList<string> Roles,
    string PlanCode,
    string PlanName,
    int TemplatesUsed,
    int MaxTemplates,
    int InvoicesCount,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record AdminUserDetailDto(
    Guid Id,
    string FullName,
    string Email,
    string JobTitle,
    string? CompanyName,
    bool IsActive,
    bool EmailConfirmed,
    IReadOnlyList<string> Roles,
    string PlanCode,
    string PlanName,
    int? TemplateLimitOverride,
    int? MonthlyInvoiceLimitOverride,
    int EffectiveMaxTemplates,
    int? EffectiveMaxMonthlyInvoices,
    int CustomersCount,
    int ProductsCount,
    int TemplatesCount,
    int InvoicesCount,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record UpdateUserStatusRequest(
    bool IsActive,
    string? Reason);

public sealed record UpdateUserQuotaRequest(
    int? TemplateLimitOverride,
    int? MonthlyInvoiceLimitOverride);

public sealed record AuditLogDto(
    Guid Id,
    Guid? ActorUserId,
    string? ActorEmail,
    string Action,
    string EntityType,
    string? EntityId,
    string MetadataJson,
    string? IpAddress,
    string? CorrelationId,
    DateTime CreatedAt);

public sealed record SystemHealthCheckEntryDto(
    string Name,
    string Status,
    string? Description,
    double DurationMs);

public sealed record SystemHealthDto(
    string OverallStatus,
    string Version,
    string StorageProvider,
    DateTime CheckedAtUtc,
    IReadOnlyList<SystemHealthCheckEntryDto> Checks);

