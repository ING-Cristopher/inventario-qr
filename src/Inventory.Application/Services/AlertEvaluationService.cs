using System.Net;
using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using Inventory.Domain.Entities;
using Inventory.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Services;

public sealed class AlertEvaluationService(
    IApplicationDbContext db,
    IUserDirectory userDirectory,
    IEmailSender emailSender,
    IAppOptions appOptions) : IAlertEvaluationService
{
    public async Task<AlertEvaluationResultDto> EvaluateAndDispatchAsync(
        DateOnly? referenceDate = null,
        CancellationToken ct = default)
    {
        var today = referenceDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var now = DateTimeOffset.UtcNow;

        var existingKeys = (await db.Notifications
            .AsNoTracking()
            .Select(n => n.DeduplicationKey)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        var managerUsers = await userDirectory.GetUsersByRolesAsync(["Encargado", "Admin"], ct);
        var encargados = managerUsers.Where(u => u.IsActive && u.Roles.Contains("Encargado")).ToList();
        var adminsAndEncargados = managerUsers.Where(u => u.IsActive).ToList();

        var plans = await db.MaintenancePlans
            .AsNoTracking()
            .Include(p => p.Asset)
            .Where(p => p.IsActive &&
                        p.Asset.Status != AssetStatus.Retired &&
                        p.Asset.Status != AssetStatus.Lost &&
                        p.NextDueDate <= today.AddDays(30))
            .ToListAsync(ct);

        var warranties = await db.Warranties
            .AsNoTracking()
            .Include(w => w.Asset)
            .Where(w => w.Asset.Status != AssetStatus.Retired &&
                        w.Asset.Status != AssetStatus.Lost &&
                        w.EndDate <= today.AddDays(30))
            .ToListAsync(ct);

        var extraUserIds = plans
            .Where(p => p.ResponsibleUserId.HasValue)
            .Select(p => p.ResponsibleUserId!.Value)
            .Distinct()
            .ToList();
        var extraUsersMap = await userDirectory.GetUsersMapAsync(extraUserIds, ct);

        var created = 0;
        var sent = 0;
        var failed = 0;

        foreach (var plan in plans)
        {
            var daysRemaining = plan.NextDueDate.DayNumber - today.DayNumber;
            var window = ClassifyWindow(daysRemaining, isWarranty: false);
            if (window is null) continue;

            var recipients = new Dictionary<Guid, UserSummaryDto>();
            foreach (var u in encargados) recipients[u.Id] = u;
            if (plan.ResponsibleUserId.HasValue &&
                extraUsersMap.TryGetValue(plan.ResponsibleUserId.Value, out var resp) &&
                resp.IsActive)
            {
                recipients[resp.Id] = resp;
            }

            var type = daysRemaining < 0 ? NotificationType.MaintenanceOverdue : NotificationType.MaintenanceDue;
            var title = daysRemaining < 0
                ? $"Mantenimiento VENCIDO: {plan.Asset.Name} ({plan.Asset.InternalTag})"
                : $"Mantenimiento próximo ({daysRemaining}d): {plan.Asset.Name} ({plan.Asset.InternalTag})";
            var message = daysRemaining < 0
                ? $"El plan '{plan.Title}' para {plan.Asset.Name} [{plan.Asset.InternalTag}] venció el {plan.NextDueDate:yyyy-MM-dd} ({Math.Abs(daysRemaining)} días de retraso)."
                : $"El plan '{plan.Title}' para {plan.Asset.Name} [{plan.Asset.InternalTag}] vence el {plan.NextDueDate:yyyy-MM-dd} (en {daysRemaining} días).";

            foreach (var recipient in recipients.Values)
            {
                var dedupKey = $"plan:{plan.Id}:user:{recipient.Id}:{window}:{plan.NextDueDate:yyyy-MM-dd}";
                var result = await DispatchSingleAsync(
                    existingKeys,
                    recipient,
                    plan.AssetId,
                    plan.Asset.PublicCode,
                    type,
                    title,
                    message,
                    dedupKey,
                    now,
                    ct);

                created += result.Created;
                sent += result.Sent;
                failed += result.Failed;
            }
        }

        foreach (var warranty in warranties)
        {
            var daysRemaining = warranty.EndDate.DayNumber - today.DayNumber;
            var window = ClassifyWindow(daysRemaining, isWarranty: true);
            if (window is null) continue;

            var type = daysRemaining < 0 ? NotificationType.WarrantyExpired : NotificationType.WarrantyExpiring;
            var title = daysRemaining < 0
                ? $"Garantía VENCIDA: {warranty.Asset.Name} ({warranty.Asset.InternalTag})"
                : $"Garantía por vencer ({daysRemaining}d): {warranty.Asset.Name} ({warranty.Asset.InternalTag})";
            var message = daysRemaining < 0
                ? $"La garantía con {warranty.Provider} del equipo {warranty.Asset.Name} [{warranty.Asset.InternalTag}] expiró el {warranty.EndDate:yyyy-MM-dd}."
                : $"La garantía con {warranty.Provider} del equipo {warranty.Asset.Name} [{warranty.Asset.InternalTag}] vence el {warranty.EndDate:yyyy-MM-dd} (en {daysRemaining} días).";

            foreach (var recipient in adminsAndEncargados)
            {
                var dedupKey = $"warranty:{warranty.Id}:user:{recipient.Id}:{window}:{warranty.EndDate:yyyy-MM-dd}";
                var result = await DispatchSingleAsync(
                    existingKeys,
                    recipient,
                    warranty.AssetId,
                    warranty.Asset.PublicCode,
                    type,
                    title,
                    message,
                    dedupKey,
                    now,
                    ct);

                created += result.Created;
                sent += result.Sent;
                failed += result.Failed;
            }
        }

        if (created > 0)
        {
            await db.SaveChangesAsync(ct);
        }

        return new AlertEvaluationResultDto(created, sent, failed);
    }

    private async Task<(int Created, int Sent, int Failed)> DispatchSingleAsync(
        HashSet<string> existingKeys,
        UserSummaryDto recipient,
        Guid assetId,
        string publicCode,
        NotificationType type,
        string title,
        string message,
        string dedupKey,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (!existingKeys.Add(dedupKey))
        {
            return (0, 0, 0);
        }

        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = recipient.Id,
            AssetId = assetId,
            Type = type,
            Channel = NotificationChannel.Email,
            Title = title,
            Message = message,
            DeduplicationKey = dedupKey,
            Status = NotificationStatus.Pending,
            CreatedAt = now
        };

        var assetUrl = $"{appOptions.PublicBaseUrl.TrimEnd('/')}/a/{publicCode}";
        var safeTitle = WebUtility.HtmlEncode(title);
        var safeMessage = WebUtility.HtmlEncode(message);
        var safeUrl = WebUtility.HtmlEncode(assetUrl);

        var htmlBody = $"""
            <div style="font-family: sans-serif; line-height: 1.5; color: #1e293b;">
              <h2 style="margin-bottom: 8px;">{safeTitle}</h2>
              <p>{safeMessage}</p>
              <p><a href="{safeUrl}" style="display:inline-block;padding:10px 16px;background:#0f172a;color:#fff;text-decoration:none;border-radius:6px;">Ver ficha del equipo</a></p>
              <hr style="border:none;border-top:1px solid #e2e8f0;margin-top:20px;" />
              <small style="color:#64748b;">InventarioQR - Sistema de control de activos y mantenimiento preventivo</small>
            </div>
            """;

        var textBody = $"{title}\n\n{message}\n\nVer ficha: {assetUrl}";

        var sent = 0;
        var failed = 0;
        try
        {
            await emailSender.SendAsync(recipient.Email, recipient.FullName, title, htmlBody, textBody, ct);
            notification.MarkAsSent(DateTimeOffset.UtcNow);
            sent = 1;
        }
        catch (Exception ex)
        {
            notification.MarkAsFailed(ex.Message);
            failed = 1;
        }

        db.Notifications.Add(notification);
        return (1, sent, failed);
    }

    private static string? ClassifyWindow(int daysRemaining, bool isWarranty)
    {
        if (daysRemaining < 0) return isWarranty ? "expired" : "overdue";
        if (daysRemaining <= 1) return "d1";
        if (daysRemaining <= 7) return "d7";
        if (daysRemaining <= 15) return "d15";
        if (daysRemaining <= 30) return "d30";
        return null;
    }
}
