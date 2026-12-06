using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Products;
using SuccessInvoice.Infrastructure.Data;
using SuccessInvoice.Repositories.Common;

namespace SuccessInvoice.Repositories.Interfaces;

public interface IProductRepository
{
    Task<PagedResult<Product>> GetPagedAsync(Guid userId, ProductQueryRequest query, CancellationToken cancellationToken = default);
    Task<Product?> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<List<Product>> GetByIdsAsync(Guid userId, IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
    Task<bool> ExistsByCodeAsync(Guid userId, string productCode, Guid? excludeId = null, CancellationToken cancellationToken = default);
    Task AddAsync(Product product, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class ProductRepository(ApplicationDbContext db) : IProductRepository
{
    private static readonly IReadOnlyDictionary<string, Expression<Func<Product, object>>> SortColumns =
        new Dictionary<string, Expression<Func<Product, object>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["productCode"] = x => x.ProductCode,
            ["name"] = x => x.Name,
            ["unitOfMeasurement"] = x => x.UnitOfMeasurement,
            ["productionCost"] = x => x.ProductionCost ?? 0m,
            ["basePrice"] = x => x.BasePrice,
            ["defaultTaxRate"] = x => x.DefaultTaxRate ?? 0m,
            ["createdAt"] = x => x.CreatedAt,
            ["updatedAt"] = x => x.UpdatedAt
        };

    public async Task<PagedResult<Product>> GetPagedAsync(
        Guid userId,
        ProductQueryRequest query,
        CancellationToken cancellationToken = default)
    {
        query.Normalize();

        IQueryable<Product> q = db.Products
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.ToLower();
            q = q.Where(p =>
                p.ProductCode.ToLower().Contains(term) ||
                p.Name.ToLower().Contains(term) ||
                (p.Description != null && p.Description.ToLower().Contains(term)) ||
                p.UnitOfMeasurement.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(query.UnitOfMeasurement))
        {
            var uom = query.UnitOfMeasurement.Trim().ToLower();
            q = q.Where(p => p.UnitOfMeasurement.ToLower() == uom);
        }

        if (query.MinPrice.HasValue)
            q = q.Where(p => p.BasePrice >= query.MinPrice.Value);

        if (query.MaxPrice.HasValue)
            q = q.Where(p => p.BasePrice <= query.MaxPrice.Value);

        var resolvedSort = QueryableExtensions.ResolveSortColumn(query.SortBy, SortColumns, "createdAt");
        q = q.ApplySorting(resolvedSort, query.SortDirection, SortColumns, "createdAt");

        return await q.ToPagedResultAsync(query, x => x, resolvedSort, cancellationToken);
    }

    public Task<Product?> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        db.Products.FirstOrDefaultAsync(p => p.UserId == userId && p.Id == id && p.IsActive, cancellationToken);

    public Task<List<Product>> GetByIdsAsync(Guid userId, IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idSet = ids.Distinct().ToList();
        return db.Products
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.IsActive && idSet.Contains(p.Id))
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsByCodeAsync(Guid userId, string productCode, Guid? excludeId = null, CancellationToken cancellationToken = default) =>
        db.Products.AnyAsync(p =>
            p.UserId == userId &&
            p.IsActive &&
            p.ProductCode.ToLower() == productCode.ToLower() &&
            (!excludeId.HasValue || p.Id != excludeId.Value), cancellationToken);

    public async Task AddAsync(Product product, CancellationToken cancellationToken = default) =>
        await db.Products.AddAsync(product, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);
}

