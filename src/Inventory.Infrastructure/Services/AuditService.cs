using System.Text.Json;
using Inventory.Application.Abstractions;
using Inventory.Domain.Entities;

namespace Inventory.Infrastructure.Services;

public sealed class AuditService(
    IApplicationDbContext db,
    ICurrentUserService currentUser) : IAuditService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task LogAsync(
        Guid? assetId,
        string action,
        string entityName,
        string entityId,
        object? changes,
        CancellationToken ct = default)
    {
        var entry = new AuditLog
        {
            Id = Guid.NewGuid(),
            AssetId = assetId,
            UserId = currentUser.UserId,
            UserEmail = currentUser.Email,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            ChangesJson = changes is null ? "{}" : JsonSerializer.Serialize(changes, JsonOptions),
            IpAddress = currentUser.IpAddress,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.AuditLogs.Add(entry);
        await db.SaveChangesAsync(ct);
    }
}
