namespace SuccessInvoice.Domain.Exceptions;

public abstract class AppException : Exception
{
    public int StatusCode { get; }
    public string ErrorCode { get; }
    public object? Details { get; }

    protected AppException(string message, int statusCode, string errorCode, object? details = null)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        Details = details;
    }
}

public sealed class NotFoundException(string message, string errorCode = "NOT_FOUND")
    : AppException(message, 404, errorCode);

public sealed class BadRequestException(string message, string errorCode = "BAD_REQUEST", object? details = null)
    : AppException(message, 400, errorCode, details);

public sealed class ConflictException(string message, string errorCode = "CONFLICT", object? details = null)
    : AppException(message, 409, errorCode, details);

public sealed class UnauthorizedException(string message, string errorCode = "UNAUTHORIZED")
    : AppException(message, 401, errorCode);

public sealed class ForbiddenException(string message, string errorCode = "FORBIDDEN", object? details = null)
    : AppException(message, 403, errorCode, details);

public sealed class QuotaExceededException(string message, object? details = null)
    : AppException(message, 403, "QUOTA_EXCEEDED", details);

public sealed class ValidationAppException(IDictionary<string, string[]> errors, string message = "One or more validation errors occurred.")
    : AppException(message, 400, "VALIDATION_ERROR", errors);

