namespace SuccessInvoice.DTOs.Auth;

public sealed record RegisterRequest(
    string FullName,
    string JobTitle,
    string? CompanyName,
    string Email,
    string Password,
    string ConfirmPassword);

public sealed record LoginRequest(
    string Email,
    string Password);

public sealed record ConfirmEmailRequest(
    Guid UserId,
    string Token);

public sealed record ResendConfirmationRequest(
    string Email);

public sealed record ForgotPasswordRequest(
    string Email);

public sealed record ResetPasswordRequest(
    string Email,
    string Token,
    string NewPassword,
    string ConfirmPassword);

public sealed record UpdateProfileRequest(
    string FullName,
    string JobTitle,
    string? CompanyName,
    string? CompanyAddress = null,
    string? CompanyPhone = null,
    string? CompanyEmail = null,
    string? CompanyTaxId = null,
    string? DefaultCurrency = null);

public sealed record QuotaUsageDto(
    string PlanCode,
    string PlanName,
    int TemplatesUsed,
    int MaxTemplates,
    int MonthlyInvoicesUsed,
    int? MaxMonthlyInvoices);

public sealed record UserProfileDto(
    Guid Id,
    string FullName,
    string JobTitle,
    string? CompanyName,
    string? CompanyAddress,
    string? CompanyPhone,
    string? CompanyEmail,
    string? CompanyTaxId,
    string? CompanyLogoUrl,
    string DefaultCurrency,
    string Email,
    bool EmailConfirmed,
    bool IsActive,
    IReadOnlyList<string> Roles,
    QuotaUsageDto Quota,
    DateTime? LastLoginAt,
    DateTime CreatedAt);

public sealed record AuthTokenResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    UserProfileDto User);

