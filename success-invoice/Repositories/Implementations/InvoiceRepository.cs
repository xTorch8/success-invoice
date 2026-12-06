using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Invoices;
using SuccessInvoice.Infrastructure.Data;
using SuccessInvoice.Repositories.Common;

namespace SuccessInvoice.Repositories.Interfaces;

public interface IInvoiceRepository
{
    Task<PagedResult<Invoice>> GetPagedAsync(Guid userId, InvoiceQueryRequest query, CancellationToken cancellationToken = default);
    Task<Invoice?> GetByIdWithDetailsAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsByNumberAsync(Guid userId, string invoiceNumber, Guid? excludeId = null, CancellationToken cancellationToken = default);
    Task AddAsync(Invoice invoice, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class InvoiceRepository(ApplicationDbContext db) : IInvoiceRepository
{
    private static readonly IReadOnlyDictionary<string, Expression<Func<Invoice, object>>> SortColumns =
        new Dictionary<string, Expression<Func<Invoice, object>>>(StringComparer.OrdinalIgnoreCase)
        {
            ["invoiceNumber"] = x => x.InvoiceNumber,
            ["customerName"] = x => x.Customer.FullName,
            ["templateName"] = x => x.Template.Name,
            ["issueDate"] = x => x.IssueDate,
            ["dueDate"] = x => x.DueDate,
            ["status"] = x => x.Status,
            ["subtotal"] = x => x.Subtotal,
            ["taxAmount"] = x => x.TaxAmount,
            ["totalAmount"] = x => x.TotalAmount,
            ["paidAmount"] = x => x.PaidAmount,
            ["createdAt"] = x => x.CreatedAt,
            ["updatedAt"] = x => x.UpdatedAt
        };

    public async Task<PagedResult<Invoice>> GetPagedAsync(
        Guid userId,
        InvoiceQueryRequest query,
        CancellationToken cancellationToken = default)
    {
        query.Normalize();

        IQueryable<Invoice> q = db.Invoices
            .AsNoTracking()
            .Include(i => i.Customer)
            .Include(i => i.Template)
            .Where(i => i.UserId == userId && i.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.ToLower();
            q = q.Where(i =>
                i.InvoiceNumber.ToLower().Contains(term) ||
                i.Customer.FullName.ToLower().Contains(term) ||
                i.Customer.CustomerCode.ToLower().Contains(term) ||
                i.Template.Name.ToLower().Contains(term));
        }

        if (query.Status.HasValue)
            q = q.Where(i => i.Status == query.Status.Value);

        if (query.CustomerId.HasValue)
            q = q.Where(i => i.CustomerId == query.CustomerId.Value);

        if (query.TemplateId.HasValue)
            q = q.Where(i => i.TemplateId == query.TemplateId.Value);

        if (query.IssueFrom.HasValue)
            q = q.Where(i => i.IssueDate >= query.IssueFrom.Value);

        if (query.IssueTo.HasValue)
            q = q.Where(i => i.IssueDate <= query.IssueTo.Value);

        if (query.DueFrom.HasValue)
            q = q.Where(i => i.DueDate >= query.DueFrom.Value);

        if (query.DueTo.HasValue)
            q = q.Where(i => i.DueDate <= query.DueTo.Value);

        var resolvedSort = QueryableExtensions.ResolveSortColumn(query.SortBy, SortColumns, "createdAt");
        q = q.ApplySorting(resolvedSort, query.SortDirection, SortColumns, "createdAt");

        return await q.ToPagedResultAsync(query, x => x, resolvedSort, cancellationToken);
    }

    public Task<Invoice?> GetByIdWithDetailsAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        db.Invoices
            .Include(i => i.Items.OrderBy(item => item.SortOrder))
            .Include(i => i.Customer)
            .Include(i => i.Template)
            .FirstOrDefaultAsync(i => i.UserId == userId && i.Id == id && i.IsActive, cancellationToken);

    public Task<bool> ExistsByNumberAsync(Guid userId, string invoiceNumber, Guid? excludeId = null, CancellationToken cancellationToken = default) =>
        db.Invoices.AnyAsync(i =>
            i.UserId == userId &&
            i.IsActive &&
            i.InvoiceNumber.ToLower() == invoiceNumber.ToLower() &&
            (!excludeId.HasValue || i.Id != excludeId.Value), cancellationToken);

    public async Task AddAsync(Invoice invoice, CancellationToken cancellationToken = default) =>
        await db.Invoices.AddAsync(invoice, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);
}

