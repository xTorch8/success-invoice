using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Serilog.Context;
using SuccessInvoice.Domain.Exceptions;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.Infrastructure.Data;
using SuccessInvoice.Infrastructure.Identity;

namespace SuccessInvoice.Infrastructure.Middleware;

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    private static readonly Regex SafeCorrelationIdRegex = new(@"^[A-Za-z0-9\-_]{1,64}$", RegexOptions.Compiled);

    public async Task InvokeAsync(HttpContext context)
    {
        var rawIncoming = context.Request.Headers.TryGetValue(HeaderName, out var incoming)
            ? incoming.ToString().Trim()
            : null;
        var correlationId = !string.IsNullOrWhiteSpace(rawIncoming) && SafeCorrelationIdRegex.IsMatch(rawIncoming)
            ? rawIncoming
            : Guid.NewGuid().ToString("N");

        context.Items["CorrelationId"] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }
}

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
            if (context.Request.Path.StartsWithSegments("/api/v1/auth", StringComparison.OrdinalIgnoreCase) ||
                context.User.Identity?.IsAuthenticated == true)
            {
                headers["Cache-Control"] = "no-store";
                headers["Pragma"] = "no-cache";
            }
            return Task.CompletedTask;
        });

        await next(context);
    }
}

public sealed class ActiveUserMiddleware(RequestDelegate next, IMemoryCache cache)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string GetCacheKey(Guid userId) => $"user_active:{userId}";

    public async Task InvokeAsync(HttpContext context, ICurrentUserService currentUser, ApplicationDbContext db)
    {
        if (currentUser.IsAuthenticated && currentUser.UserId.HasValue)
        {
            var userId = currentUser.UserId.Value;
            var cacheKey = GetCacheKey(userId);

            if (!cache.TryGetValue(cacheKey, out bool isActive))
            {
                isActive = await db.Users
                    .AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => u.IsActive)
                    .FirstOrDefaultAsync(context.RequestAborted);

                cache.Set(cacheKey, isActive, TimeSpan.FromMinutes(2));
            }

            if (!isActive)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                var response = ApiResponse<object>.Fail(
                    StatusCodes.Status403Forbidden,
                    "Your account has been deactivated. Please contact an administrator.",
                    "ACCOUNT_DEACTIVATED",
                    traceId: currentUser.CorrelationId);
                await context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
                return;
            }
        }

        await next(context);
    }
}

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IHostEnvironment environment) : IExceptionHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = httpContext.Items["CorrelationId"] as string ?? httpContext.TraceIdentifier;

        ApiResponse<object> response;
        int statusCode;

        switch (exception)
        {
            case AppException appEx:
                statusCode = appEx.StatusCode;
                response = ApiResponse<object>.Fail(statusCode, appEx.Message, appEx.ErrorCode, appEx.Details, traceId);
                logger.LogWarning("Handled application error [{ErrorCode}] ({StatusCode}): {Message} | TraceId={TraceId}",
                    appEx.ErrorCode, statusCode, appEx.Message, traceId);
                break;

            case DbUpdateConcurrencyException:
                statusCode = StatusCodes.Status409Conflict;
                response = ApiResponse<object>.Fail(
                    statusCode,
                    "The resource was modified by another request. Please refresh and try again.",
                    "CONCURRENCY_CONFLICT",
                    traceId: traceId);
                logger.LogWarning(exception, "Concurrency conflict | TraceId={TraceId}", traceId);
                break;

            case FluentValidation.ValidationException valEx:
                statusCode = StatusCodes.Status400BadRequest;
                var errorDict = valEx.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                response = ApiResponse<object>.Fail(
                    statusCode,
                    "One or more validation errors occurred.",
                    "VALIDATION_ERROR",
                    errorDict,
                    traceId);
                break;

            default:
                statusCode = StatusCodes.Status500InternalServerError;
                var detail = environment.IsDevelopment() ? exception.Message : null;
                response = ApiResponse<object>.Fail(
                    statusCode,
                    "An unexpected error occurred while processing your request.",
                    "INTERNAL_SERVER_ERROR",
                    detail,
                    traceId);
                logger.LogError(exception, "Unhandled exception | TraceId={TraceId}", traceId);
                break;
        }

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/json";
        await httpContext.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions), cancellationToken);
        return true;
    }
}

