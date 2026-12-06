using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Exceptions;
using SuccessInvoice.DTOs.Auth;
using SuccessInvoice.Infrastructure.Email;
using SuccessInvoice.Infrastructure.Identity;
using SuccessInvoice.Infrastructure.Storage;
using SuccessInvoice.Repositories.Interfaces;
using SuccessInvoice.Services.Interfaces;

namespace SuccessInvoice.Services.Interfaces;

public interface IAuthService
{
    Task<string> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken = default);
    Task ResendConfirmationAsync(ResendConfirmationRequest request, CancellationToken cancellationToken = default);
    Task<(AuthTokenResponse Response, string RawRefreshToken, DateTime RefreshExpiresAt)> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<(AuthTokenResponse Response, string RawRefreshToken, DateTime RefreshExpiresAt)?> RefreshAsync(string rawRefreshToken, CancellationToken cancellationToken = default);
    Task LogoutAsync(string? rawRefreshToken, CancellationToken cancellationToken = default);
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default);
    Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserProfileDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken = default);
    Task<UserProfileDto> UploadCompanyLogoAsync(Guid userId, IFormFile file, CancellationToken cancellationToken = default);
    Task<DownloadedBlobResult> DownloadCompanyLogoAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserProfileDto> DeleteCompanyLogoAsync(Guid userId, CancellationToken cancellationToken = default);
}

public sealed class AuthService(
    UserManager<ApplicationUser> userManager,
    IRefreshTokenRepository refreshTokenRepo,
    ITokenService tokenService,
    IQuotaService quotaService,
    IEmailService emailService,
    IBlobStorageService blobStorage,
    IAuditLogService auditLogService,
    ICurrentUserService currentUser,
    IOptions<EmailSettings> emailOptions,
    IOptions<StorageSettings> storageOptions) : IAuthService
{
    private readonly EmailSettings _emailSettings = emailOptions.Value;
    private readonly StorageSettings _storageSettings = storageOptions.Value;
    private static readonly HashSet<string> AllowedLogoExtensions = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".webp" };

    public async Task<string> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var existing = await userManager.FindByEmailAsync(normalizedEmail);
        if (existing is not null)
        {
            throw new ConflictException("An account with this email address already exists.", "EMAIL_ALREADY_EXISTS");
        }

        var user = new ApplicationUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            FullName = request.FullName.Trim(),
            JobTitle = request.JobTitle.Trim(),
            CompanyName = string.IsNullOrWhiteSpace(request.CompanyName) ? null : request.CompanyName.Trim(),
            IsActive = true,
            EmailConfirmed = false
        };

        var createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            var errors = createResult.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Description).ToArray());
            throw new ValidationAppException(errors, "User registration failed.");
        }

        await userManager.AddToRoleAsync(user, AppRoles.User);
        await quotaService.EnsureDefaultSubscriptionAsync(user.Id, cancellationToken);

        var rawToken = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(rawToken));
        var confirmUrl = $"{_emailSettings.FrontendBaseUrl.TrimEnd('/')}/confirm-email?userId={user.Id}&token={Uri.EscapeDataString(encodedToken)}";

        await emailService.SendEmailConfirmationAsync(user.Email!, user.FullName, confirmUrl, cancellationToken);
        await auditLogService.LogAsync("USER_REGISTERED", "ApplicationUser", user.Id.ToString(),
            new { user.Email, user.JobTitle }, user.Id, user.Email, cancellationToken);

        return "Registration successful. Please check your email to confirm your account before signing in.";
    }

    public async Task ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(request.UserId.ToString())
                   ?? throw new BadRequestException("Invalid confirmation link.", "INVALID_CONFIRMATION_TOKEN");

        if (user.EmailConfirmed)
        {
            return;
        }

        string decodedToken;
        try
        {
            decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
        }
        catch
        {
            throw new BadRequestException("Invalid or corrupted confirmation token.", "INVALID_CONFIRMATION_TOKEN");
        }

        var result = await userManager.ConfirmEmailAsync(user, decodedToken);
        if (!result.Succeeded)
        {
            throw new BadRequestException("Email confirmation failed or the link has expired.", "EMAIL_CONFIRMATION_FAILED");
        }

        await auditLogService.LogAsync("EMAIL_CONFIRMED", "ApplicationUser", user.Id.ToString(),
            null, user.Id, user.Email, cancellationToken);
    }

    public async Task ResendConfirmationAsync(ResendConfirmationRequest request, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim().ToLowerInvariant());
        if (user is null || user.EmailConfirmed || !user.IsActive)
        {
            // Non-enumerating: silently succeed
            return;
        }

        var rawToken = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(rawToken));
        var confirmUrl = $"{_emailSettings.FrontendBaseUrl.TrimEnd('/')}/confirm-email?userId={user.Id}&token={Uri.EscapeDataString(encodedToken)}";

        await emailService.SendEmailConfirmationAsync(user.Email!, user.FullName, confirmUrl, cancellationToken);
    }

    public async Task<(AuthTokenResponse Response, string RawRefreshToken, DateTime RefreshExpiresAt)> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim().ToLowerInvariant())
                   ?? throw new UnauthorizedException("Invalid email or password.", "INVALID_CREDENTIALS");

        if (await userManager.IsLockedOutAsync(user))
        {
            // Verify password first to prevent unauthenticated account-lockout enumeration
            var lockedPwdValid = await userManager.CheckPasswordAsync(user, request.Password);
            if (!lockedPwdValid)
            {
                throw new UnauthorizedException("Invalid email or password.", "INVALID_CREDENTIALS");
            }
            throw new ForbiddenException("Account is temporarily locked due to multiple failed login attempts. Please try again later.", "ACCOUNT_LOCKED");
        }

        var passwordValid = await userManager.CheckPasswordAsync(user, request.Password);
        if (!passwordValid)
        {
            await userManager.AccessFailedAsync(user);
            await auditLogService.LogAsync("LOGIN_FAILED", "ApplicationUser", user.Id.ToString(),
                new { reason = "invalid_password" }, user.Id, user.Email, cancellationToken);
            throw new UnauthorizedException("Invalid email or password.", "INVALID_CREDENTIALS");
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException("Your account has been deactivated. Please contact an administrator.", "ACCOUNT_DEACTIVATED");
        }

        if (!user.EmailConfirmed)
        {
            throw new ForbiddenException("Please confirm your email address before logging in.", "EMAIL_NOT_CONFIRMED");
        }

        await userManager.ResetAccessFailedCountAsync(user);
        user.LastLoginAt = DateTime.UtcNow;
        await userManager.UpdateAsync(user);

        var (response, rawRefresh, refreshExpires) = await IssueTokensAsync(user, cancellationToken);
        await auditLogService.LogAsync("USER_LOGIN", "ApplicationUser", user.Id.ToString(),
            null, user.Id, user.Email, cancellationToken);

        return (response, rawRefresh, refreshExpires);
    }

    public async Task<(AuthTokenResponse Response, string RawRefreshToken, DateTime RefreshExpiresAt)?> RefreshAsync(
        string rawRefreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return null;
        }

        var tokenHash = tokenService.HashToken(rawRefreshToken);
        var existing = await refreshTokenRepo.GetByHashAsync(tokenHash, cancellationToken);

        if (existing is null || !existing.IsUsable)
        {
            if (existing is { IsRevoked: true })
            {
                // Potential token reuse attack: revoke all tokens for this user
                await refreshTokenRepo.RevokeAllForUserAsync(existing.UserId, cancellationToken);
                await refreshTokenRepo.SaveChangesAsync(cancellationToken);
            }
            return null;
        }

        if (!existing.User.IsActive)
        {
            await refreshTokenRepo.RevokeAllForUserAsync(existing.UserId, cancellationToken);
            await refreshTokenRepo.SaveChangesAsync(cancellationToken);
            throw new ForbiddenException("Your account has been deactivated.", "ACCOUNT_DEACTIVATED");
        }

        var (newRaw, newHash, newExpires) = tokenService.GenerateRefreshToken();
        existing.RevokedAt = DateTime.UtcNow;
        existing.ReplacedByTokenHash = newHash;
        existing.IsActive = false;

        await refreshTokenRepo.AddAsync(new RefreshToken
        {
            UserId = existing.UserId,
            TokenHash = newHash,
            ExpiresAt = newExpires,
            CreatedByIp = currentUser.IpAddress,
            IsActive = true
        }, cancellationToken);
        await refreshTokenRepo.SaveChangesAsync(cancellationToken);

        var roles = await userManager.GetRolesAsync(existing.User);
        var (accessToken, accessExpires) = tokenService.GenerateAccessToken(existing.User, roles);
        var profile = await BuildProfileAsync(existing.User, roles, cancellationToken);

        return (new AuthTokenResponse(accessToken, accessExpires, profile), newRaw, newExpires);
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            var tokenHash = tokenService.HashToken(rawRefreshToken);
            var existing = await refreshTokenRepo.GetByHashAsync(tokenHash, cancellationToken);
            if (existing is not null && !existing.IsRevoked)
            {
                existing.RevokedAt = DateTime.UtcNow;
                existing.IsActive = false;
                await refreshTokenRepo.SaveChangesAsync(cancellationToken);
            }
        }

        if (currentUser.UserId.HasValue)
        {
            await auditLogService.LogAsync("USER_LOGOUT", "ApplicationUser", currentUser.UserId.Value.ToString(),
                cancellationToken: cancellationToken);
        }
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim().ToLowerInvariant());
        if (user is null || !user.IsActive || !user.EmailConfirmed)
        {
            // Non-enumerating: do not reveal whether the email exists
            return;
        }

        var rawToken = await userManager.GeneratePasswordResetTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(rawToken));
        var resetUrl = $"{_emailSettings.FrontendBaseUrl.TrimEnd('/')}/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(encodedToken)}";

        await emailService.SendPasswordResetAsync(user.Email!, user.FullName, resetUrl, cancellationToken);
        await auditLogService.LogAsync("PASSWORD_RESET_REQUESTED", "ApplicationUser", user.Id.ToString(),
            null, user.Id, user.Email, cancellationToken);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim().ToLowerInvariant())
                   ?? throw new BadRequestException("Password reset failed. The link may be invalid or expired.", "PASSWORD_RESET_FAILED");

        string decodedToken;
        try
        {
            decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
        }
        catch
        {
            throw new BadRequestException("Invalid or corrupted password reset token.", "INVALID_RESET_TOKEN");
        }

        var result = await userManager.ResetPasswordAsync(user, decodedToken, request.NewPassword);
        if (!result.Succeeded)
        {
            var errors = result.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Description).ToArray());
            throw new ValidationAppException(errors, "Password reset failed.");
        }

        await refreshTokenRepo.RevokeAllForUserAsync(user.Id, cancellationToken);
        await refreshTokenRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("PASSWORD_RESET_COMPLETED", "ApplicationUser", user.Id.ToString(),
            null, user.Id, user.Email, cancellationToken);
    }

    public async Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
                   ?? throw new NotFoundException("User profile not found.");
        var roles = await userManager.GetRolesAsync(user);
        return await BuildProfileAsync(user, roles, cancellationToken);
    }

    public async Task<UserProfileDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
                   ?? throw new NotFoundException("User profile not found.");

        user.FullName = request.FullName.Trim();
        user.JobTitle = request.JobTitle.Trim();
        user.CompanyName = string.IsNullOrWhiteSpace(request.CompanyName) ? null : request.CompanyName.Trim();
        user.CompanyAddress = string.IsNullOrWhiteSpace(request.CompanyAddress) ? null : request.CompanyAddress.Trim();
        user.CompanyPhone = string.IsNullOrWhiteSpace(request.CompanyPhone) ? null : request.CompanyPhone.Trim();
        user.CompanyEmail = string.IsNullOrWhiteSpace(request.CompanyEmail) ? null : request.CompanyEmail.Trim();
        user.CompanyTaxId = string.IsNullOrWhiteSpace(request.CompanyTaxId) ? null : request.CompanyTaxId.Trim();
        if (!string.IsNullOrWhiteSpace(request.DefaultCurrency))
        {
            user.DefaultCurrency = Domain.Constants.CurrencyCatalog.Normalize(request.DefaultCurrency);
        }
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedBy = userId;

        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new BadRequestException("Unable to update profile.");
        }

        await auditLogService.LogAsync("PROFILE_UPDATED", "ApplicationUser", user.Id.ToString(),
            new { user.FullName, user.JobTitle, user.CompanyName, user.CompanyAddress }, cancellationToken: cancellationToken);

        var roles = await userManager.GetRolesAsync(user);
        return await BuildProfileAsync(user, roles, cancellationToken);
    }

    public async Task<UserProfileDto> UploadCompanyLogoAsync(Guid userId, IFormFile file, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
                   ?? throw new NotFoundException("User profile not found.");

        if (file is null || file.Length == 0)
            throw new BadRequestException("Please select an image file to upload.", "EMPTY_FILE");

        if (file.Length > _storageSettings.MaxUploadSizeBytes)
            throw new BadRequestException($"Logo exceeds maximum allowed size of {_storageSettings.MaxUploadSizeBytes / (1024 * 1024)} MB.", "FILE_TOO_LARGE");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedLogoExtensions.Contains(ext))
            throw new BadRequestException("Unsupported file type. Allowed formats: PNG, JPG, JPEG, WEBP.", "UNSUPPORTED_FILE_TYPE");

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, cancellationToken);
        var bytes = ms.ToArray();

        if (!HasValidImageMagicBytes(bytes, ext))
            throw new BadRequestException("Uploaded file content does not match a valid image signature.", "INVALID_IMAGE_SIGNATURE");

        ms.Position = 0;
        var fileName = $"logo_{Guid.NewGuid():N}{ext}";
        var blobPath = $"users/{userId}/company/{fileName}";
        var contentType = ext switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };

        var oldBlobPath = user.CompanyLogoBlobPath;
        var stored = await blobStorage.UploadAsync(
            _storageSettings.TemplateAssetsContainer,
            blobPath,
            ms,
            contentType,
            new Dictionary<string, string>
            {
                ["userId"] = userId.ToString(),
                ["kind"] = "company-logo"
            },
            cancellationToken);

        user.CompanyLogoBlobPath = stored.BlobPath;
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedBy = userId;
        await userManager.UpdateAsync(user);

        if (!string.IsNullOrWhiteSpace(oldBlobPath) && oldBlobPath != stored.BlobPath)
        {
            try { await blobStorage.DeleteAsync(_storageSettings.TemplateAssetsContainer, oldBlobPath, cancellationToken); }
            catch { /* Ignore cleanup failure */ }
        }

        await auditLogService.LogAsync("COMPANY_LOGO_UPDATED", "ApplicationUser", user.Id.ToString(),
            new { blobPath = stored.BlobPath, stored.SizeBytes }, cancellationToken: cancellationToken);

        var roles = await userManager.GetRolesAsync(user);
        return await BuildProfileAsync(user, roles, cancellationToken);
    }

    public async Task<DownloadedBlobResult> DownloadCompanyLogoAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
                   ?? throw new NotFoundException("User profile not found.");

        if (string.IsNullOrWhiteSpace(user.CompanyLogoBlobPath))
            throw new NotFoundException("Company logo not configured.", "COMPANY_LOGO_NOT_FOUND");

        var downloaded = await blobStorage.DownloadAsync(_storageSettings.TemplateAssetsContainer, user.CompanyLogoBlobPath, cancellationToken)
                         ?? throw new NotFoundException("Company logo asset not found.", "COMPANY_LOGO_NOT_FOUND");

        return downloaded;
    }

    public async Task<UserProfileDto> DeleteCompanyLogoAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
                   ?? throw new NotFoundException("User profile not found.");

        if (!string.IsNullOrWhiteSpace(user.CompanyLogoBlobPath))
        {
            try { await blobStorage.DeleteAsync(_storageSettings.TemplateAssetsContainer, user.CompanyLogoBlobPath, cancellationToken); }
            catch { /* Ignore cleanup failure */ }

            user.CompanyLogoBlobPath = null;
            user.UpdatedAt = DateTime.UtcNow;
            user.UpdatedBy = userId;
            await userManager.UpdateAsync(user);

            await auditLogService.LogAsync("COMPANY_LOGO_DELETED", "ApplicationUser", user.Id.ToString(),
                cancellationToken: cancellationToken);
        }

        var roles = await userManager.GetRolesAsync(user);
        return await BuildProfileAsync(user, roles, cancellationToken);
    }

    private static bool HasValidImageMagicBytes(byte[] bytes, string ext)
    {
        if (bytes.Length < 12) return false;
        return ext switch
        {
            ".png" => bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
            ".jpg" or ".jpeg" => bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            ".webp" => bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
                       bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50,
            _ => false
        };
    }

    private async Task<(AuthTokenResponse, string, DateTime)> IssueTokensAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var roles = await userManager.GetRolesAsync(user);
        var (accessToken, accessExpires) = tokenService.GenerateAccessToken(user, roles);
        var (rawRefresh, refreshHash, refreshExpires) = tokenService.GenerateRefreshToken();

        await refreshTokenRepo.AddAsync(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            ExpiresAt = refreshExpires,
            CreatedByIp = currentUser.IpAddress,
            IsActive = true
        }, cancellationToken);
        await refreshTokenRepo.SaveChangesAsync(cancellationToken);

        var profile = await BuildProfileAsync(user, roles, cancellationToken);
        return (new AuthTokenResponse(accessToken, accessExpires, profile), rawRefresh, refreshExpires);
    }

    private async Task<UserProfileDto> BuildProfileAsync(ApplicationUser user, IList<string> roles, CancellationToken cancellationToken)
    {
        var quota = await quotaService.GetQuotaUsageAsync(user.Id, cancellationToken);
        string? companyLogoUrl = string.IsNullOrWhiteSpace(user.CompanyLogoBlobPath)
            ? null
            : $"/api/v1/auth/me/logo?v={user.UpdatedAt.Ticks}";

        return new UserProfileDto(
            user.Id,
            user.FullName,
            user.JobTitle,
            user.CompanyName,
            user.CompanyAddress,
            user.CompanyPhone,
            user.CompanyEmail,
            user.CompanyTaxId,
            companyLogoUrl,
            Domain.Constants.CurrencyCatalog.Normalize(user.DefaultCurrency),
            user.Email ?? string.Empty,
            user.EmailConfirmed,
            user.IsActive,
            roles.ToList(),
            quota,
            user.LastLoginAt,
            user.CreatedAt);
    }
}

