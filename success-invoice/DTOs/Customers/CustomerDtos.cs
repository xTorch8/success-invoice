using SuccessInvoice.DTOs.Common;

namespace SuccessInvoice.DTOs.Customers;

public sealed class CustomerQueryRequest : PagedQueryRequest
{
    public bool? HasEmail { get; set; }
    public DateTime? CreatedFrom { get; set; }
    public DateTime? CreatedTo { get; set; }
}

public sealed record CustomerRequest(
    string CustomerCode,
    string FullName,
    string? Email,
    string? PhoneNumber,
    string? Address,
    string? TaxId,
    Dictionary<string, string>? OtherInformation);

public sealed record CustomerDto(
    Guid Id,
    string CustomerCode,
    string FullName,
    string? Email,
    string? PhoneNumber,
    string? Address,
    string? TaxId,
    Dictionary<string, string> OtherInformation,
    bool IsActive,
    DateTime CreatedAt,
    Guid? CreatedBy,
    DateTime UpdatedAt,
    Guid? UpdatedBy);

