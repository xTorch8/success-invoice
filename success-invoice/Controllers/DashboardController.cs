using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Dashboard;
using SuccessInvoice.Infrastructure.Identity;
using SuccessInvoice.Services.Interfaces;

namespace SuccessInvoice.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/dashboard")]
public sealed class DashboardController(
    IDashboardService dashboardService,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<DashboardSummaryDto>>> GetSummary(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        CancellationToken cancellationToken)
    {
        var summary = await dashboardService.GetSummaryAsync(currentUser.UserId!.Value, fromDate, toDate, cancellationToken);
        return Ok(ApiResponse<DashboardSummaryDto>.Ok(summary, "Dashboard summary retrieved."));
    }

    [HttpGet("revenue-trend")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MonthlyRevenuePointDto>>>> GetRevenueTrend(
        [FromQuery] int months = 6,
        CancellationToken cancellationToken = default)
    {
        var trend = await dashboardService.GetRevenueTrendAsync(currentUser.UserId!.Value, months, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<MonthlyRevenuePointDto>>.Ok(trend, "Revenue trend retrieved."));
    }

    [HttpGet("top-entities")]
    public async Task<ActionResult<ApiResponse<TopEntitiesDto>>> GetTopEntities(CancellationToken cancellationToken)
    {
        var top = await dashboardService.GetTopEntitiesAsync(currentUser.UserId!.Value, cancellationToken);
        return Ok(ApiResponse<TopEntitiesDto>.Ok(top, "Top entities retrieved."));
    }
}

