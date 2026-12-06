using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Templates;
using SuccessInvoice.Infrastructure.Data;
using SuccessInvoice.Repositories.Common;

namespace SuccessInvoice.Repositories.Interfaces;

public interface IInvoiceTemplateRepository
{
    Task<PagedResult<InvoiceTemplate>> GetPagedAsync(Guid userId, TemplateQueryRequest query, CancellationToken cancellationToken = default);
    Task<InvoiceTemplate?> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task ClearDefaultFlagsAsync(Guid userId, Guid? excludeId = null, CancellationToken cancellationToken = default);
    Task AddAsync(InvoiceTemplate template, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class InvoiceTemplateRepository(ApplicationDbContext db) : IInvoiceTemplateRepository
{
    private static readonly IReadOnlyDictionary<string, Expression<Func<InvoiceTemplate, object>>> SortColumns =
        new Dictionary<string, Expression<Func<InvoiceTemplate, object>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["name"] = x => x.Name,
            ["pageSizePreset"] = x => x.PageSizePreset,
            ["orientation"] = x => x.Orientation,
            ["isDefault"] = x => x.IsDefault,
            ["createdAt"] = x => x.CreatedAt,
            ["updatedAt"] = x => x.UpdatedAt
        };

    public async Task<PagedResult<InvoiceTemplate>> GetPagedAsync(
        Guid userId,
        TemplateQueryRequest query,
        CancellationToken cancellationToken = default)
    {
        query.Normalize();

        IQueryable<InvoiceTemplate> q = db.InvoiceTemplates
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.ToLower();
            q = q.Where(t =>
                t.Name.ToLower().Contains(term) ||
                (t.Description != null && t.Description.ToLower().Contains(term)));
        }

        if (query.PageSizePreset.HasValue)
            q = q.Where(t => t.PageSizePreset == query.PageSizePreset.Value);

        if (query.IsDefault.HasValue)
            q = q.Where(t => t.IsDefault == query.IsDefault.Value);

        var resolvedSort = QueryableExtensions.ResolveSortColumn(query.SortBy, SortColumns, "createdAt");
        q = q.ApplySorting(resolvedSort, query.SortDirection, SortColumns, "createdAt");

        return await q.ToPagedResultAsync(query, x => x, resolvedSort, cancellationToken);
    }

    public Task<InvoiceTemplate?> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        db.InvoiceTemplates.FirstOrDefaultAsync(t => t.UserId == userId && t.Id == id && t.IsActive, cancellationToken);

    public async Task ClearDefaultFlagsAsync(Guid userId, Guid? excludeId = null, CancellationToken cancellationToken = default)
    {
        var defaults = await db.InvoiceTemplates
            .Where(t => t.UserId == userId && t.IsActive && t.IsDefault && (!excludeId.HasValue || t.Id != excludeId.Value))
            .ToListAsync(cancellationToken);

        foreach (var item in defaults)
        {
            item.IsDefault = false;
        }
    }

    public async Task AddAsync(InvoiceTemplate template, CancellationToken cancellationToken = default) =>
        await db.InvoiceTemplates.AddAsync(template, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);
}

