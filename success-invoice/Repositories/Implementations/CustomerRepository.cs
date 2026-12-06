using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Customers;
using SuccessInvoice.Infrastructure.Data;
using SuccessInvoice.Repositories.Common;

namespace SuccessInvoice.Repositories.Interfaces;

public interface ICustomerRepository
{
    Task<PagedResult<Customer>> GetPagedAsync(Guid userId, CustomerQueryRequest query, CancellationToken cancellationToken = default);
    Task<Customer?> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsByCodeAsync(Guid userId, string customerCode, Guid? excludeId = null, CancellationToken cancellationToken = default);
    Task AddAsync(Customer customer, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class CustomerRepository(ApplicationDbContext db) : ICustomerRepository
{
    private static readonly IReadOnlyDictionary<string, Expression<Func<Customer, object>>> SortColumns =
        new Dictionary<string, Expression<Func<Customer, object>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["customerCode"] = x => x.CustomerCode,
            ["fullName"] = x => x.FullName,
            ["email"] = x => x.Email ?? string.Empty,
            ["phoneNumber"] = x => x.PhoneNumber ?? string.Empty,
            ["address"] = x => x.Address ?? string.Empty,
            ["taxId"] = x => x.TaxId ?? string.Empty,
            ["createdAt"] = x => x.CreatedAt,
            ["updatedAt"] = x => x.UpdatedAt
        };

    public async Task<PagedResult<Customer>> GetPagedAsync(
        Guid userId,
        CustomerQueryRequest query,
        CancellationToken cancellationToken = default)
    {
        query.Normalize();

        IQueryable<Customer> q = db.Customers
            .AsNoTracking()
            .Where(c => c.UserId == userId && c.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.ToLower();
            q = q.Where(c =>
                c.CustomerCode.ToLower().Contains(term) ||
                c.FullName.ToLower().Contains(term) ||
                (c.Email != null && c.Email.ToLower().Contains(term)) ||
                (c.PhoneNumber != null && c.PhoneNumber.ToLower().Contains(term)) ||
                (c.Address != null && c.Address.ToLower().Contains(term)));
        }

        if (query.HasEmail.HasValue)
        {
            q = query.HasEmail.Value
                ? q.Where(c => c.Email != null && c.Email != "")
                : q.Where(c => c.Email == null || c.Email == "");
        }

        if (query.CreatedFrom.HasValue)
            q = q.Where(c => c.CreatedAt >= query.CreatedFrom.Value);

        if (query.CreatedTo.HasValue)
            q = q.Where(c => c.CreatedAt <= query.CreatedTo.Value);

        var resolvedSort = QueryableExtensions.ResolveSortColumn(query.SortBy, SortColumns, "createdAt");
        q = q.ApplySorting(resolvedSort, query.SortDirection, SortColumns, "createdAt");

        return await q.ToPagedResultAsync(query, x => x, resolvedSort, cancellationToken);
    }

    public Task<Customer?> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        db.Customers.FirstOrDefaultAsync(c => c.UserId == userId && c.Id == id && c.IsActive, cancellationToken);

    public Task<bool> ExistsByCodeAsync(Guid userId, string customerCode, Guid? excludeId = null, CancellationToken cancellationToken = default) =>
        db.Customers.AnyAsync(c =>
            c.UserId == userId &&
            c.IsActive &&
            c.CustomerCode.ToLower() == customerCode.ToLower() &&
            (!excludeId.HasValue || c.Id != excludeId.Value), cancellationToken);

    public async Task AddAsync(Customer customer, CancellationToken cancellationToken = default) =>
        await db.Customers.AddAsync(customer, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);
}

