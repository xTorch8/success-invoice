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
        [FromQuery] string? currency = null,
        [FromQuery] bool refreshRates = false,
        CancellationToken cancellationToken = default)
    {
        var summary = await dashboardService.GetSummaryAsync(
            currentUser.UserId!.Value, fromDate, toDate, currency, refreshRates, cancellationToken);
        return Ok(ApiResponse<DashboardSummaryDto>.Ok(summary, "Dashboard summary retrieved."));
    }

    [HttpGet("revenue-trend")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MonthlyRevenuePointDto>>>> GetRevenueTrend(
        [FromQuery] int months = 6,
        [FromQuery] string? currency = null,
        [FromQuery] bool refreshRates = false,
        CancellationToken cancellationToken = default)
    {
        var trend = await dashboardService.GetRevenueTrendAsync(
            currentUser.UserId!.Value, months, currency, refreshRates, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<MonthlyRevenuePointDto>>.Ok(trend, "Revenue trend retrieved."));
    }

    [HttpGet("top-entities")]
    public async Task<ActionResult<ApiResponse<TopEntitiesDto>>> GetTopEntities(
        [FromQuery] string? currency = null,
        [FromQuery] bool refreshRates = false,
        CancellationToken cancellationToken = default)
    {
        var top = await dashboardService.GetTopEntitiesAsync(
            currentUser.UserId!.Value, currency, refreshRates, cancellationToken);
        return Ok(ApiResponse<TopEntitiesDto>.Ok(top, "Top entities retrieved."));
    }
}
