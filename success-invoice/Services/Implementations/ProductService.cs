using System.Text.Json;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Exceptions;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Products;
using SuccessInvoice.Repositories.Interfaces;

namespace SuccessInvoice.Services.Interfaces;

public interface IProductService
{
    Task<PagedResult<ProductDto>> GetPagedAsync(Guid userId, ProductQueryRequest query, CancellationToken cancellationToken = default);
    Task<ProductDto> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<ProductDto> CreateAsync(Guid userId, ProductRequest request, CancellationToken cancellationToken = default);
    Task<ProductDto> UpdateAsync(Guid userId, Guid id, ProductRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}

public sealed class ProductService(
    IProductRepository productRepo,
    IAuditLogService auditLogService) : IProductService
{
    public async Task<PagedResult<ProductDto>> GetPagedAsync(Guid userId, ProductQueryRequest query, CancellationToken cancellationToken = default)
    {
        var paged = await productRepo.GetPagedAsync(userId, query, cancellationToken);
        return new PagedResult<ProductDto>
        {
            Items = paged.Items.Select(MapToDto).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            SortBy = paged.SortBy,
            SortDirection = paged.SortDirection
        };
    }

    public async Task<ProductDto> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var product = await productRepo.GetByIdAsync(userId, id, cancellationToken)
                      ?? throw new NotFoundException("Product not found.", "PRODUCT_NOT_FOUND");
        return MapToDto(product);
    }

    public async Task<ProductDto> CreateAsync(Guid userId, ProductRequest request, CancellationToken cancellationToken = default)
    {
        var code = request.ProductCode.Trim();
        if (await productRepo.ExistsByCodeAsync(userId, code, null, cancellationToken))
        {
            throw new ConflictException($"Product ID '{code}' already exists.", "PRODUCT_CODE_EXISTS");
        }

        var product = new Product
        {
            UserId = userId,
            ProductCode = code,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            UnitOfMeasurement = request.UnitOfMeasurement.Trim(),
            ProductionCost = request.ProductionCost,
            BasePrice = request.BasePrice,
            DefaultTaxRate = request.DefaultTaxRate,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "USD" : request.Currency.Trim().ToUpperInvariant(),
            OtherInformationJson = SerializeOtherInfo(request.OtherInformation),
            IsActive = true
        };

        await productRepo.AddAsync(product, cancellationToken);
        await productRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("PRODUCT_CREATED", "Product", product.Id.ToString(),
            new { product.ProductCode, product.Name, product.BasePrice }, cancellationToken: cancellationToken);

        return MapToDto(product);
    }

    public async Task<ProductDto> UpdateAsync(Guid userId, Guid id, ProductRequest request, CancellationToken cancellationToken = default)
    {
        var product = await productRepo.GetByIdAsync(userId, id, cancellationToken)
                      ?? throw new NotFoundException("Product not found.", "PRODUCT_NOT_FOUND");

        var code = request.ProductCode.Trim();
        if (await productRepo.ExistsByCodeAsync(userId, code, id, cancellationToken))
        {
            throw new ConflictException($"Product ID '{code}' already exists.", "PRODUCT_CODE_EXISTS");
        }

        product.ProductCode = code;
        product.Name = request.Name.Trim();
        product.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        product.UnitOfMeasurement = request.UnitOfMeasurement.Trim();
        product.ProductionCost = request.ProductionCost;
        product.BasePrice = request.BasePrice;
        product.DefaultTaxRate = request.DefaultTaxRate;
        product.Currency = string.IsNullOrWhiteSpace(request.Currency) ? product.Currency : request.Currency.Trim().ToUpperInvariant();
        product.OtherInformationJson = SerializeOtherInfo(request.OtherInformation);

        await productRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("PRODUCT_UPDATED", "Product", product.Id.ToString(),
            new { product.ProductCode, product.Name, product.BasePrice }, cancellationToken: cancellationToken);

        return MapToDto(product);
    }

    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var product = await productRepo.GetByIdAsync(userId, id, cancellationToken)
                      ?? throw new NotFoundException("Product not found.", "PRODUCT_NOT_FOUND");

        product.IsActive = false;
        await productRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("PRODUCT_DELETED", "Product", product.Id.ToString(),
            new { product.ProductCode }, cancellationToken: cancellationToken);
    }

    private static string SerializeOtherInfo(Dictionary<string, string>? dict)
    {
        if (dict is null || dict.Count == 0) return "{}";
        var cleaned = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in dict)
        {
            var key = kv.Key?.Trim();
            if (string.IsNullOrWhiteSpace(key)) continue;
            cleaned[key] = (kv.Value ?? string.Empty).Trim();
        }
        return JsonSerializer.Serialize(cleaned);
    }

    private static Dictionary<string, string> DeserializeOtherInfo(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static ProductDto MapToDto(Product p) => new(
        p.Id,
        p.ProductCode,
        p.Name,
        p.Description,
        p.UnitOfMeasurement,
        p.ProductionCost,
        p.BasePrice,
        p.DefaultTaxRate,
        p.Currency,
        DeserializeOtherInfo(p.OtherInformationJson),
        p.IsActive,
        p.CreatedAt,
        p.CreatedBy,
        p.UpdatedAt,
        p.UpdatedBy);
}

