using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.DTOs.Auth;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.Infrastructure.Identity;
using SuccessInvoice.Services.Interfaces;

namespace SuccessInvoice.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    IAuthService authService,
    ICurrentUserService currentUser,
    IOptions<JwtSettings> jwtOptions,
    IHostEnvironment environment) : ControllerBase
{
    private readonly JwtSettings _jwtSettings = jwtOptions.Value;

    [HttpGet("job-options")]
    [AllowAnonymous]
    public ActionResult<ApiResponse<IReadOnlyList<string>>> GetJobOptions() =>
        Ok(ApiResponse<IReadOnlyList<string>>.Ok(JobTitleCatalog.Options, "Job title options retrieved."));

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<object>>> Register(
        [FromBody] RegisterRequest request,
        [FromServices] IValidator<RegisterRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var message = await authService.RegisterAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<object>.Created(new { email = request.Email.Trim().ToLowerInvariant() }, message));
    }

    [HttpPost("confirm-email")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<object>>> ConfirmEmail(
        [FromBody] ConfirmEmailRequest request,
        [FromServices] IValidator<ConfirmEmailRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        await authService.ConfirmEmailAsync(request, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { confirmed = true }, "Email confirmed successfully. You can now sign in."));
    }

    [HttpPost("resend-confirmation")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<object>>> ResendConfirmation(
        [FromBody] ResendConfirmationRequest request,
        [FromServices] IValidator<ResendConfirmationRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        await authService.ResendConfirmationAsync(request, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { sent = true }, "If an unconfirmed account exists for that email, a confirmation link has been sent."));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<AuthTokenResponse>>> Login(
        [FromBody] LoginRequest request,
        [FromServices] IValidator<LoginRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var (response, rawRefresh, refreshExpires) = await authService.LoginAsync(request, cancellationToken);
        SetRefreshTokenCookie(rawRefresh, refreshExpires);
        return Ok(ApiResponse<AuthTokenResponse>.Ok(response, "Signed in successfully."));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<AuthTokenResponse>>> Refresh(CancellationToken cancellationToken)
    {
        if (!Request.Cookies.TryGetValue(_jwtSettings.RefreshTokenCookieName, out var rawRefresh) ||
            string.IsNullOrWhiteSpace(rawRefresh))
        {
            return Unauthorized(ApiResponse<AuthTokenResponse>.Fail(
                StatusCodes.Status401Unauthorized,
                "No active session. Please sign in.",
                "REFRESH_TOKEN_MISSING",
                traceId: currentUser.CorrelationId));
        }

        var refreshed = await authService.RefreshAsync(rawRefresh, cancellationToken);
        if (refreshed is null)
        {
            Response.Cookies.Delete(_jwtSettings.RefreshTokenCookieName, BuildRefreshTokenCookieOptions(DateTime.UtcNow.AddDays(-1)));
            return Unauthorized(ApiResponse<AuthTokenResponse>.Fail(
                StatusCodes.Status401Unauthorized,
                "Session has expired. Please sign in again.",
                "REFRESH_TOKEN_INVALID",
                traceId: currentUser.CorrelationId));
        }

        var (response, newRawRefresh, refreshExpires) = refreshed.Value;
        SetRefreshTokenCookie(newRawRefresh, refreshExpires);
        return Ok(ApiResponse<AuthTokenResponse>.Ok(response, "Session refreshed."));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> Logout(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(_jwtSettings.RefreshTokenCookieName, out var rawRefresh);
        await authService.LogoutAsync(rawRefresh, cancellationToken);
        Response.Cookies.Delete(_jwtSettings.RefreshTokenCookieName, BuildRefreshTokenCookieOptions(DateTime.UtcNow.AddDays(-1)));
        return Ok(ApiResponse<object>.Ok(new { logged_out = true }, "Signed out successfully."));
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<object>>> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        [FromServices] IValidator<ForgotPasswordRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        await authService.ForgotPasswordAsync(request, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { sent = true }, "If an active account matches that email, a password reset link has been sent."));
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<object>>> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        [FromServices] IValidator<ResetPasswordRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        await authService.ResetPasswordAsync(request, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { reset = true }, "Your password has been reset successfully."));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserProfileDto>>> Me(CancellationToken cancellationToken)
    {
        var profile = await authService.GetProfileAsync(currentUser.UserId!.Value, cancellationToken);
        return Ok(ApiResponse<UserProfileDto>.Ok(profile, "Profile retrieved."));
    }

    [HttpPut("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserProfileDto>>> UpdateMe(
        [FromBody] UpdateProfileRequest request,
        [FromServices] IValidator<UpdateProfileRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var profile = await authService.UpdateProfileAsync(currentUser.UserId!.Value, request, cancellationToken);
        return Ok(ApiResponse<UserProfileDto>.Ok(profile, "Settings updated successfully."));
    }

    [HttpPost("me/logo")]
    [Authorize]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<UserProfileDto>>> UploadCompanyLogo(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        var profile = await authService.UploadCompanyLogoAsync(currentUser.UserId!.Value, file, cancellationToken);
        return Ok(ApiResponse<UserProfileDto>.Ok(profile, "Company logo uploaded successfully."));
    }

    [HttpGet("me/logo")]
    [Authorize]
    public async Task<IActionResult> DownloadCompanyLogo(CancellationToken cancellationToken)
    {
        var logo = await authService.DownloadCompanyLogoAsync(currentUser.UserId!.Value, cancellationToken);
        return File(logo.Content, logo.ContentType);
    }

    [HttpDelete("me/logo")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserProfileDto>>> DeleteCompanyLogo(CancellationToken cancellationToken)
    {
        var profile = await authService.DeleteCompanyLogoAsync(currentUser.UserId!.Value, cancellationToken);
        return Ok(ApiResponse<UserProfileDto>.Ok(profile, "Company logo removed successfully."));
    }

    private void SetRefreshTokenCookie(string token, DateTime expiresAt)
    {
        Response.Cookies.Append(_jwtSettings.RefreshTokenCookieName, token, BuildRefreshTokenCookieOptions(expiresAt));
    }

    private CookieOptions BuildRefreshTokenCookieOptions(DateTime expiresAt) => new()
    {
        HttpOnly = true,
        Secure = !environment.IsDevelopment() || Request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Expires = expiresAt,
        Path = "/api/v1/auth"
    };
}

