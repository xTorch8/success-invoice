using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SuccessInvoice.Domain.Interfaces;
using SuccessInvoice.Infrastructure.Identity;

namespace SuccessInvoice.Infrastructure.Data;

public sealed class AuditingSaveChangesInterceptor(ICurrentUserService currentUser) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplyAuditMetadata(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyAuditMetadata(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyAuditMetadata(DbContext? context)
    {
        if (context is null) return;

        var utcNow = DateTime.UtcNow;
        var actorId = currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries<IAuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = entry.Entity.CreatedAt == default ? utcNow : entry.Entity.CreatedAt;
                entry.Entity.CreatedBy ??= actorId;
                entry.Entity.UpdatedAt = utcNow;
                entry.Entity.UpdatedBy ??= actorId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Property(x => x.CreatedAt).IsModified = false;
                entry.Property(x => x.CreatedBy).IsModified = false;
                entry.Entity.UpdatedAt = utcNow;
                entry.Entity.UpdatedBy = actorId ?? entry.Entity.UpdatedBy;
            }
        }
    }
}

