using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Services;

public sealed class DashboardService(
    IApplicationDbContext db,
    ICurrentUserService currentUser)
{
    public async Task<DashboardSummaryDto> GetSummaryAsync(int days = 30, CancellationToken ct = default)
    {
        var windowDays = Math.Clamp(days, 1, 365);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var userId = currentUser.UserId;

        var totalAssets = await db.Assets.CountAsync(ct);
        var activeAssets = await db.Assets.CountAsync(a => a.Status == AssetStatus.Active, ct);
        var inRepairAssets = await db.Assets.CountAsync(a => a.Status == AssetStatus.InRepair, ct);
        var retiredOrLostAssets = await db.Assets.CountAsync(a => a.Status == AssetStatus.Retired || a.Status == AssetStatus.Lost, ct);
        var assignedAssets = await db.Assignments.CountAsync(a => a.ReturnedAt == null, ct);

        var overdueMaintenances = await db.MaintenancePlans
            .CountAsync(p => p.IsActive &&
                             p.Asset.Status != AssetStatus.Retired &&
                             p.Asset.Status != AssetStatus.Lost &&
                             p.NextDueDate < today, ct);

        var dueSoonLimit = today.AddDays(windowDays);
        var dueSoonMaintenances = await db.MaintenancePlans
            .CountAsync(p => p.IsActive &&
                             p.Asset.Status != AssetStatus.Retired &&
                             p.Asset.Status != AssetStatus.Lost &&
                             p.NextDueDate >= today &&
                             p.NextDueDate <= dueSoonLimit, ct);

        var expiringWarranties = await db.Warranties
            .CountAsync(w => w.Asset.Status != AssetStatus.Retired &&
                             w.Asset.Status != AssetStatus.Lost &&
                             w.EndDate <= dueSoonLimit, ct);

        var unreadNotifications = userId.HasValue
            ? await db.Notifications.CountAsync(n => n.UserId == userId.Value && n.ReadAt == null, ct)
            : 0;

        var upcoming = await GetUpcomingAsync(windowDays, ct);

        return new DashboardSummaryDto(
            totalAssets,
            activeAssets,
            inRepairAssets,
            retiredOrLostAssets,
            assignedAssets,
            overdueMaintenances,
            dueSoonMaintenances,
            expiringWarranties,
            unreadNotifications,
            upcoming);
    }

    public async Task<IReadOnlyList<UpcomingItemDto>> GetUpcomingAsync(int days = 30, CancellationToken ct = default)
    {
        var windowDays = Math.Clamp(days, 1, 365);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var cutoff = today.AddDays(windowDays);

        var plans = await db.MaintenancePlans
            .AsNoTracking()
            .Where(p => p.IsActive &&
                        p.Asset.Status != AssetStatus.Retired &&
                        p.Asset.Status != AssetStatus.Lost &&
                        p.NextDueDate <= cutoff)
            .Select(p => new
            {
                p.Id,
                p.AssetId,
                AssetName = p.Asset.Name,
                p.Asset.InternalTag,
                p.Asset.PublicCode,
                p.Title,
                p.NextDueDate
            })
            .ToListAsync(ct);

        var warranties = await db.Warranties
            .AsNoTracking()
            .Where(w => w.Asset.Status != AssetStatus.Retired &&
                        w.Asset.Status != AssetStatus.Lost &&
                        w.EndDate <= cutoff)
            .Select(w => new
            {
                w.Id,
                w.AssetId,
                AssetName = w.Asset.Name,
                w.Asset.InternalTag,
                w.Asset.PublicCode,
                w.Provider,
                w.EndDate
            })
            .ToListAsync(ct);

        var items = new List<UpcomingItemDto>(plans.Count + warranties.Count);
        items.AddRange(plans.Select(p => new UpcomingItemDto(
            "Maintenance",
            p.Id,
            p.AssetId,
            p.AssetName,
            p.InternalTag,
            p.PublicCode,
            p.Title,
            p.NextDueDate,
            p.NextDueDate.DayNumber - today.DayNumber)));

        items.AddRange(warranties.Select(w => new UpcomingItemDto(
            "Warranty",
            w.Id,
            w.AssetId,
            w.AssetName,
            w.InternalTag,
            w.PublicCode,
            $"Garantía ({w.Provider})",
            w.EndDate,
            w.EndDate.DayNumber - today.DayNumber)));

        return items.OrderBy(i => i.DaysRemaining).ThenBy(i => i.AssetInternalTag).ToList();
    }

    public async Task<PagedResult<NotificationDto>> GetNotificationsAsync(
        bool unreadOnly = false,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Usuario no autenticado.");
        var normalizedPage = Math.Max(1, page);
        var normalizedSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId);

        if (unreadOnly)
        {
            query = query.Where(n => n.ReadAt == null);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(n => n.CreatedAt)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .Select(n => new NotificationDto(
                n.Id,
                n.AssetId,
                n.Asset != null ? n.Asset.Name : null,
                n.Asset != null ? n.Asset.PublicCode : null,
                n.Type,
                n.Channel,
                n.Title,
                n.Message,
                n.Status,
                n.CreatedAt,
                n.SentAt,
                n.ReadAt))
            .ToListAsync(ct);

        return new PagedResult<NotificationDto>(items, total, normalizedPage, normalizedSize);
    }

    public async Task MarkNotificationReadAsync(Guid id, CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Usuario no autenticado.");
        var notification = await db.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, ct)
            ?? throw new NotFoundException("Notificación no encontrada.");

        notification.MarkAsRead(DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(
        Guid? assetId = null,
        int page = 1,
        int pageSize = 30,
        CancellationToken ct = default)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedSize = Math.Clamp(pageSize, 1, 100);

        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (assetId.HasValue)
        {
            query = query.Where(a => a.AssetId == assetId.Value);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((normalizedPage - 1) * normalizedSize)
            .Take(normalizedSize)
            .Select(a => new AuditLogDto(
                a.Id,
                a.AssetId,
                a.UserId,
                a.UserEmail,
                a.Action,
                a.EntityName,
                a.EntityId,
                a.ChangesJson,
                a.IpAddress,
                a.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<AuditLogDto>(items, total, normalizedPage, normalizedSize);
    }
}
