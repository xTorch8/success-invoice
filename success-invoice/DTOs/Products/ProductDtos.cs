using SuccessInvoice.DTOs.Common;

namespace SuccessInvoice.DTOs.Products;

public sealed class ProductQueryRequest : PagedQueryRequest
{
    public string? UnitOfMeasurement { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
}

public sealed record ProductRequest(
    string ProductCode,
    string Name,
    string? Description,
    string UnitOfMeasurement,
    decimal? ProductionCost,
    decimal BasePrice,
    decimal? DefaultTaxRate,
    string? Currency,
    Dictionary<string, string>? OtherInformation);

public sealed record ProductDto(
    Guid Id,
    string ProductCode,
    string Name,
    string? Description,
    string UnitOfMeasurement,
    decimal? ProductionCost,
    decimal BasePrice,
    decimal? DefaultTaxRate,
    string Currency,
    Dictionary<string, string> OtherInformation,
    bool IsActive,
    DateTime CreatedAt,
    Guid? CreatedBy,
    DateTime UpdatedAt,
    Guid? UpdatedBy);

