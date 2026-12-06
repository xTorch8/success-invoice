using System.Text.Json.Serialization;
using SuccessInvoice.Domain.Constants;

namespace SuccessInvoice.DTOs.Common;

public sealed class ApiError
{
    [JsonPropertyName("code")]
    public string Code { get; init; } = "INTERNAL_ERROR";

    [JsonPropertyName("details")]
    public object? Details { get; init; }

    [JsonPropertyName("trace_id")]
    public string? TraceId { get; init; }
}

public sealed class ApiResponse<T>
{
    [JsonPropertyName("is_success")]
    public bool IsSuccess { get; init; }

    [JsonPropertyName("status_code")]
    public int StatusCode { get; init; }

    [JsonPropertyName("payload")]
    public T? Payload { get; init; }

    [JsonPropertyName("error")]
    public ApiError? Error { get; init; }

    [JsonPropertyName("message")]
    public string Message { get; init; } = string.Empty;

    public static ApiResponse<T> Ok(T payload, string message = "Success", int statusCode = 200) => new()
    {
        IsSuccess = true,
        StatusCode = statusCode,
        Payload = payload,
        Error = null,
        Message = message
    };

    public static ApiResponse<T> Created(T payload, string message = "Created successfully.") =>
        Ok(payload, message, 201);

    public static ApiResponse<T> Fail(
        int statusCode,
        string message,
        string errorCode,
        object? details = null,
        string? traceId = null) => new()
    {
        IsSuccess = false,
        StatusCode = statusCode,
        Payload = default,
        Error = new ApiError
        {
            Code = errorCode,
            Details = details,
            TraceId = traceId
        },
        Message = message
    };
}

public sealed class PagedResult<T>
{
    [JsonPropertyName("items")]
    public IReadOnlyList<T> Items { get; init; } = [];

    [JsonPropertyName("page_number")]
    public int PageNumber { get; init; }

    [JsonPropertyName("page_size")]
    public int PageSize { get; init; }

    [JsonPropertyName("total_count")]
    public int TotalCount { get; init; }

    [JsonPropertyName("total_pages")]
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 0;

    [JsonPropertyName("has_previous")]
    public bool HasPrevious => PageNumber > 1;

    [JsonPropertyName("has_next")]
    public bool HasNext => PageNumber < TotalPages;

    [JsonPropertyName("sort_by")]
    public string? SortBy { get; init; }

    [JsonPropertyName("sort_direction")]
    public string SortDirection { get; init; } = "desc";
}

public class PagedQueryRequest
{
    public int PageNumber { get; set; } = PaginationDefaults.DefaultPageNumber;
    public int PageSize { get; set; } = PaginationDefaults.DefaultPageSize;
    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; } = "desc";

    public void Normalize()
    {
        if (PageNumber < 1) PageNumber = PaginationDefaults.DefaultPageNumber;
        if (!PaginationDefaults.AllowedPageSizes.Contains(PageSize))
        {
            PageSize = PaginationDefaults.DefaultPageSize;
        }

        SortDirection = string.Equals(SortDirection, "asc", StringComparison.OrdinalIgnoreCase)
            ? "asc"
            : "desc";
        Search = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
    }
}

