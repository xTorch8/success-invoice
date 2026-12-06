using System.Text.Json;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Infrastructure.Data;
using SuccessInvoice.Infrastructure.Identity;

namespace SuccessInvoice.Services.Interfaces;

public interface IAuditLogService
{
    Task LogAsync(
        string action,
        string entityType,
        string? entityId = null,
        object? metadata = null,
        Guid? actorUserIdOverride = null,
        string? actorEmailOverride = null,
        CancellationToken cancellationToken = default);
}

public sealed class AuditLogService(
    ApplicationDbContext db,
    ICurrentUserService currentUser,
    ILogger<AuditLogService> logger) : IAuditLogService
{
    public async Task LogAsync(
        string action,
        string entityType,
        string? entityId = null,
        object? metadata = null,
        Guid? actorUserIdOverride = null,
        string? actorEmailOverride = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var entry = new AuditLog
            {
                ActorUserId = actorUserIdOverride ?? currentUser.UserId,
                ActorEmail = actorEmailOverride ?? currentUser.Email,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                MetadataJson = metadata is null ? "{}" : JsonSerializer.Serialize(metadata),
                IpAddress = currentUser.IpAddress,
                CorrelationId = currentUser.CorrelationId,
                IsActive = true
            };

            db.AuditLogs.Add(entry);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to persist audit log for {Action} on {EntityType}", action, entityType);
        }
    }
}

