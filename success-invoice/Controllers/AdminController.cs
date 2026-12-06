using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.DTOs.Admin;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.Infrastructure.Identity;
using SuccessInvoice.Services.Interfaces;

namespace SuccessInvoice.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/v1/admin")]
public sealed class AdminController(
    IAdminService adminService,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<ApiResponse<AdminOverviewDto>>> GetOverview(CancellationToken cancellationToken)
    {
        var overview = await adminService.GetOverviewAsync(cancellationToken);
        return Ok(ApiResponse<AdminOverviewDto>.Ok(overview, "Admin overview retrieved."));
    }

    [HttpGet("users")]
    public async Task<ActionResult<ApiResponse<PagedResult<AdminUserListItemDto>>>> GetUsers(
        [FromQuery] AdminUserQueryRequest query,
        CancellationToken cancellationToken)
    {
        var users = await adminService.GetUsersAsync(query, cancellationToken);
        return Ok(ApiResponse<PagedResult<AdminUserListItemDto>>.Ok(users, "Users retrieved successfully."));
    }

    [HttpGet("users/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AdminUserDetailDto>>> GetUserDetail(Guid id, CancellationToken cancellationToken)
    {
        var detail = await adminService.GetUserDetailAsync(id, cancellationToken);
        return Ok(ApiResponse<AdminUserDetailDto>.Ok(detail, "User details retrieved."));
    }

    [HttpPatch("users/{id:guid}/status")]
    public async Task<ActionResult<ApiResponse<AdminUserDetailDto>>> UpdateUserStatus(
        Guid id,
        [FromBody] UpdateUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        var detail = await adminService.UpdateUserStatusAsync(currentUser.UserId!.Value, id, request, cancellationToken);
        var msg = request.IsActive ? "User activated successfully." : "User deactivated successfully.";
        return Ok(ApiResponse<AdminUserDetailDto>.Ok(detail, msg));
    }

    [HttpPatch("users/{id:guid}/quota")]
    public async Task<ActionResult<ApiResponse<AdminUserDetailDto>>> UpdateUserQuota(
        Guid id,
        [FromBody] UpdateUserQuotaRequest request,
        CancellationToken cancellationToken)
    {
        var detail = await adminService.UpdateUserQuotaAsync(currentUser.UserId!.Value, id, request, cancellationToken);
        return Ok(ApiResponse<AdminUserDetailDto>.Ok(detail, "User quota updated successfully."));
    }

    [HttpGet("audit-logs")]
    public async Task<ActionResult<ApiResponse<PagedResult<AuditLogDto>>>> GetAuditLogs(
        [FromQuery] AuditLogQueryRequest query,
        CancellationToken cancellationToken)
    {
        var logs = await adminService.GetAuditLogsAsync(query, cancellationToken);
        return Ok(ApiResponse<PagedResult<AuditLogDto>>.Ok(logs, "Audit logs retrieved."));
    }

    [HttpGet("system-health")]
    public async Task<ActionResult<ApiResponse<SystemHealthDto>>> GetSystemHealth(CancellationToken cancellationToken)
    {
        var health = await adminService.GetSystemHealthAsync(cancellationToken);
        return Ok(ApiResponse<SystemHealthDto>.Ok(health, "System health retrieved."));
    }
}

