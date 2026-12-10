using FluentValidation;
using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using Inventory.Domain.Entities;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Services;

public sealed class MaintenanceService(
    IApplicationDbContext db,
    IUserDirectory userDirectory,
    ICurrentUserService currentUser,
    IAuditService audit,
    IValidator<CreateWarrantyRequest> createWarrantyValidator,
    IValidator<UpdateWarrantyRequest> updateWarrantyValidator,
    IValidator<CreateMaintenancePlanRequest> createPlanValidator,
    IValidator<UpdateMaintenancePlanRequest> updatePlanValidator,
    IValidator<CreateMaintenanceRecordRequest> createRecordValidator)
{
    public async Task<WarrantyDto> CreateWarrantyAsync(Guid assetId, CreateWarrantyRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(createWarrantyValidator, request, ct);

        if (!await db.Assets.AnyAsync(a => a.Id == assetId, ct))
        {
            throw new NotFoundException("Activo no encontrado.");
        }

        var entity = new Warranty
        {
            Id = Guid.NewGuid(),
            AssetId = assetId,
            Provider = request.Provider.Trim(),
            Terms = request.Terms?.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };
        entity.SetDates(request.StartDate, request.EndDate);

        db.Warranties.Add(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(assetId, "WarrantyCreated", nameof(Warranty), entity.Id.ToString(),
            new { entity.Provider, entity.StartDate, entity.EndDate }, ct);

        return new WarrantyDto(entity.Id, entity.AssetId, entity.Provider, entity.StartDate, entity.EndDate, entity.Terms, entity.CreatedAt);
    }

    public async Task<WarrantyDto> UpdateWarrantyAsync(Guid warrantyId, UpdateWarrantyRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(updateWarrantyValidator, request, ct);

        var entity = await db.Warranties.FirstOrDefaultAsync(w => w.Id == warrantyId, ct)
            ?? throw new NotFoundException("Garantía no encontrada.");

        entity.Provider = request.Provider.Trim();
        entity.Terms = request.Terms?.Trim();
        entity.SetDates(request.StartDate, request.EndDate);

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(entity.AssetId, "WarrantyUpdated", nameof(Warranty), entity.Id.ToString(),
            new { entity.Provider, entity.StartDate, entity.EndDate }, ct);

        return new WarrantyDto(entity.Id, entity.AssetId, entity.Provider, entity.StartDate, entity.EndDate, entity.Terms, entity.CreatedAt);
    }

    public async Task DeleteWarrantyAsync(Guid warrantyId, CancellationToken ct = default)
    {
        var entity = await db.Warranties.FirstOrDefaultAsync(w => w.Id == warrantyId, ct)
            ?? throw new NotFoundException("Garantía no encontrada.");

        db.Warranties.Remove(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(entity.AssetId, "WarrantyDeleted", nameof(Warranty), warrantyId.ToString(),
            new { entity.Provider, entity.EndDate }, ct);
    }

    public async Task<MaintenancePlanDto> CreatePlanAsync(Guid assetId, CreateMaintenancePlanRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(createPlanValidator, request, ct);

        if (!await db.Assets.AnyAsync(a => a.Id == assetId, ct))
        {
            throw new NotFoundException("Activo no encontrado.");
        }

        string? responsibleName = null;
        if (request.ResponsibleUserId.HasValue)
        {
            var user = await userDirectory.FindByIdAsync(request.ResponsibleUserId.Value, ct)
                ?? throw new NotFoundException("Usuario responsable no encontrado.");
            responsibleName = user.FullName;
        }

        var now = DateTimeOffset.UtcNow;
        var entity = new MaintenancePlan
        {
            Id = Guid.NewGuid(),
            AssetId = assetId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            IntervalDays = request.IntervalDays,
            NextDueDate = request.NextDueDate,
            ResponsibleUserId = request.ResponsibleUserId,
            IsActive = request.IsActive,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.MaintenancePlans.Add(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(assetId, "MaintenancePlanCreated", nameof(MaintenancePlan), entity.Id.ToString(),
            new { entity.Title, entity.IntervalDays, entity.NextDueDate }, ct);

        return new MaintenancePlanDto(
            entity.Id, entity.AssetId, entity.Title, entity.Description, entity.IntervalDays,
            entity.NextDueDate, entity.ResponsibleUserId, responsibleName, entity.IsActive,
            entity.CreatedAt, entity.UpdatedAt);
    }

    public async Task<MaintenancePlanDto> UpdatePlanAsync(Guid planId, UpdateMaintenancePlanRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(updatePlanValidator, request, ct);

        var entity = await db.MaintenancePlans.FirstOrDefaultAsync(p => p.Id == planId, ct)
            ?? throw new NotFoundException("Plan de mantenimiento no encontrado.");

        string? responsibleName = null;
        if (request.ResponsibleUserId.HasValue)
        {
            var user = await userDirectory.FindByIdAsync(request.ResponsibleUserId.Value, ct)
                ?? throw new NotFoundException("Usuario responsable no encontrado.");
            responsibleName = user.FullName;
        }

        entity.Title = request.Title.Trim();
        entity.Description = request.Description?.Trim();
        entity.IntervalDays = request.IntervalDays;
        entity.NextDueDate = request.NextDueDate;
        entity.ResponsibleUserId = request.ResponsibleUserId;
        entity.IsActive = request.IsActive;
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(entity.AssetId, "MaintenancePlanUpdated", nameof(MaintenancePlan), entity.Id.ToString(),
            new { entity.Title, entity.IntervalDays, entity.NextDueDate, entity.IsActive }, ct);

        return new MaintenancePlanDto(
            entity.Id, entity.AssetId, entity.Title, entity.Description, entity.IntervalDays,
            entity.NextDueDate, entity.ResponsibleUserId, responsibleName, entity.IsActive,
            entity.CreatedAt, entity.UpdatedAt);
    }

    public async Task DeletePlanAsync(Guid planId, CancellationToken ct = default)
    {
        var entity = await db.MaintenancePlans.FirstOrDefaultAsync(p => p.Id == planId, ct)
            ?? throw new NotFoundException("Plan de mantenimiento no encontrado.");

        db.MaintenancePlans.Remove(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(entity.AssetId, "MaintenancePlanDeleted", nameof(MaintenancePlan), planId.ToString(),
            new { entity.Title }, ct);
    }

    public async Task<MaintenanceRecordDto> RegisterRecordAsync(Guid assetId, CreateMaintenanceRecordRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(createRecordValidator, request, ct);

        var technicianId = currentUser.UserId ?? throw new ForbiddenException("Usuario no autenticado.");

        var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == assetId, ct)
            ?? throw new NotFoundException("Activo no encontrado.");

        MaintenancePlan? plan = null;
        if (request.MaintenancePlanId.HasValue)
        {
            plan = await db.MaintenancePlans
                .FirstOrDefaultAsync(p => p.Id == request.MaintenancePlanId.Value && p.AssetId == assetId, ct)
                ?? throw new NotFoundException("El plan de mantenimiento no existe para este activo.");
        }

        var now = DateTimeOffset.UtcNow;
        var performedAt = request.PerformedAt ?? now;
        DateOnly? nextDueCalculated = null;

        if (plan is not null && request.Type == MaintenanceType.Preventive)
        {
            nextDueCalculated = plan.RecalculateNextDueDate(DateOnly.FromDateTime(performedAt.UtcDateTime));
        }

        if (request.NewAssetStatus.HasValue)
        {
            asset.ChangeStatus(request.NewAssetStatus.Value, now);
        }
        else
        {
            asset.UpdatedAt = now;
        }

        var record = new MaintenanceRecord
        {
            Id = Guid.NewGuid(),
            AssetId = assetId,
            MaintenancePlanId = plan?.Id,
            Type = request.Type,
            PerformedAt = performedAt,
            TechnicianUserId = technicianId,
            Description = request.Description.Trim(),
            Cost = request.Cost,
            PartsUsed = request.PartsUsed?.Trim(),
            NextDueDateCalculated = nextDueCalculated,
            CreatedAt = now
        };

        db.MaintenanceRecords.Add(record);
        await db.SaveChangesAsync(ct);

        await audit.LogAsync(assetId, "MaintenanceRegistered", nameof(MaintenanceRecord), record.Id.ToString(),
            new { record.Type, record.MaintenancePlanId, record.Cost, NextDueDateCalculated = nextDueCalculated, NewStatus = request.NewAssetStatus }, ct);

        var users = await userDirectory.GetUsersMapAsync([technicianId], ct);
        return new MaintenanceRecordDto(
            record.Id,
            record.AssetId,
            record.MaintenancePlanId,
            plan?.Title,
            record.Type,
            record.PerformedAt,
            record.TechnicianUserId,
            users.GetValueOrDefault(technicianId)?.FullName,
            record.Description,
            record.Cost,
            record.PartsUsed,
            record.NextDueDateCalculated,
            record.CreatedAt);
    }

    public async Task<IReadOnlyList<MaintenanceRecordDto>> ListRecordsAsync(Guid assetId, CancellationToken ct = default)
    {
        if (!await db.Assets.AnyAsync(a => a.Id == assetId, ct))
        {
            throw new NotFoundException("Activo no encontrado.");
        }

        var rows = await db.MaintenanceRecords
            .AsNoTracking()
            .Include(r => r.MaintenancePlan)
            .Where(r => r.AssetId == assetId)
            .OrderByDescending(r => r.PerformedAt)
            .ToListAsync(ct);

        var users = await userDirectory.GetUsersMapAsync(rows.Select(r => r.TechnicianUserId).Distinct(), ct);

        return rows.Select(r => new MaintenanceRecordDto(
            r.Id,
            r.AssetId,
            r.MaintenancePlanId,
            r.MaintenancePlan?.Title,
            r.Type,
            r.PerformedAt,
            r.TechnicianUserId,
            users.GetValueOrDefault(r.TechnicianUserId)?.FullName,
            r.Description,
            r.Cost,
            r.PartsUsed,
            r.NextDueDateCalculated,
            r.CreatedAt)).ToList();
    }
}
