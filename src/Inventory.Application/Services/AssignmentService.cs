using FluentValidation;
using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using Inventory.Domain.Entities;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Services;

public sealed class AssignmentService(
    IApplicationDbContext db,
    IUserDirectory userDirectory,
    ICurrentUserService currentUser,
    IAuditService audit,
    IValidator<AssignAssetRequest> assignValidator)
{
    public async Task<AssignmentDto> AssignAsync(Guid assetId, AssignAssetRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(assignValidator, request, ct);

        var actorId = currentUser.UserId ?? throw new ForbiddenException("Usuario no autenticado.");

        var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == assetId, ct)
            ?? throw new NotFoundException("Activo no encontrado.");

        asset.EnsureCanBeAssigned();

        if (await db.Assignments.AnyAsync(a => a.AssetId == assetId && a.ReturnedAt == null, ct))
        {
            throw new ConflictException($"El activo '{asset.InternalTag}' ya tiene una asignación vigente.");
        }

        var assigneeName = request.AssigneeName?.Trim();
        var department = request.Department?.Trim();

        if (request.AssigneeUserId.HasValue)
        {
            var assignee = await userDirectory.FindByIdAsync(request.AssigneeUserId.Value, ct)
                ?? throw new NotFoundException("El usuario responsable especificado no existe.");
            if (!assignee.IsActive)
            {
                throw new DomainException("No se puede asignar un equipo a un usuario inactivo.");
            }
            assigneeName = assignee.FullName;
            department ??= assignee.Department;
        }

        if (string.IsNullOrWhiteSpace(assigneeName))
        {
            throw new ValidationAppException("El nombre del responsable es obligatorio.",
                new Dictionary<string, string[]> { ["assigneeName"] = ["Debe indicar un responsable."] });
        }

        var now = DateTimeOffset.UtcNow;
        var entity = new Assignment
        {
            Id = Guid.NewGuid(),
            AssetId = asset.Id,
            AssigneeUserId = request.AssigneeUserId,
            AssigneeName = assigneeName,
            Department = department,
            AssignedAt = now,
            DeliveredByUserId = actorId,
            Notes = request.Notes?.Trim()
        };

        asset.UpdatedAt = now;
        db.Assignments.Add(entity);
        await db.SaveChangesAsync(ct);

        await audit.LogAsync(asset.Id, "AssetAssigned", nameof(Assignment), entity.Id.ToString(),
            new { asset.InternalTag, entity.AssigneeUserId, entity.AssigneeName, entity.Department }, ct);

        var users = await userDirectory.GetUsersMapAsync([actorId], ct);
        return new AssignmentDto(
            entity.Id,
            asset.Id,
            asset.Name,
            asset.InternalTag,
            asset.PublicCode,
            entity.AssigneeUserId,
            entity.AssigneeName,
            entity.Department,
            entity.AssignedAt,
            entity.ReturnedAt,
            entity.DeliveredByUserId,
            users.GetValueOrDefault(actorId)?.FullName,
            entity.Notes,
            entity.ReturnNotes);
    }

    public async Task<AssignmentDto> ReturnAsync(Guid assetId, ReturnAssetRequest request, CancellationToken ct = default)
    {
        var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == assetId, ct)
            ?? throw new NotFoundException("Activo no encontrado.");

        var assignment = await db.Assignments
            .FirstOrDefaultAsync(a => a.AssetId == assetId && a.ReturnedAt == null, ct)
            ?? throw new NotFoundException("El activo no tiene una asignación vigente para devolver.");

        var now = DateTimeOffset.UtcNow;
        assignment.Return(request.ReturnNotes?.Trim(), now);
        asset.UpdatedAt = now;

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(asset.Id, "AssetReturned", nameof(Assignment), assignment.Id.ToString(),
            new { asset.InternalTag, assignment.AssigneeName, assignment.ReturnNotes }, ct);

        var users = await userDirectory.GetUsersMapAsync([assignment.DeliveredByUserId], ct);
        return new AssignmentDto(
            assignment.Id,
            asset.Id,
            asset.Name,
            asset.InternalTag,
            asset.PublicCode,
            assignment.AssigneeUserId,
            assignment.AssigneeName,
            assignment.Department,
            assignment.AssignedAt,
            assignment.ReturnedAt,
            assignment.DeliveredByUserId,
            users.GetValueOrDefault(assignment.DeliveredByUserId)?.FullName,
            assignment.Notes,
            assignment.ReturnNotes);
    }

    public async Task<IReadOnlyList<AssignmentDto>> GetHistoryAsync(Guid assetId, CancellationToken ct = default)
    {
        if (!await db.Assets.AnyAsync(a => a.Id == assetId, ct))
        {
            throw new NotFoundException("Activo no encontrado.");
        }

        var rows = await db.Assignments
            .AsNoTracking()
            .Include(a => a.Asset)
            .Where(a => a.AssetId == assetId)
            .OrderByDescending(a => a.AssignedAt)
            .ToListAsync(ct);

        return await MapAssignmentsAsync(rows, ct);
    }

    public async Task<IReadOnlyList<AssignmentDto>> GetMyAssignmentsAsync(bool activeOnly = true, CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Usuario no autenticado.");

        var query = db.Assignments
            .AsNoTracking()
            .Include(a => a.Asset)
            .Where(a => a.AssigneeUserId == userId);

        if (activeOnly)
        {
            query = query.Where(a => a.ReturnedAt == null);
        }

        var rows = await query
            .OrderByDescending(a => a.AssignedAt)
            .ToListAsync(ct);

        return await MapAssignmentsAsync(rows, ct);
    }

    private async Task<IReadOnlyList<AssignmentDto>> MapAssignmentsAsync(List<Assignment> rows, CancellationToken ct)
    {
        var userIds = rows.Select(r => r.DeliveredByUserId).Distinct().ToList();
        var users = await userDirectory.GetUsersMapAsync(userIds, ct);

        return rows.Select(r => new AssignmentDto(
            r.Id,
            r.AssetId,
            r.Asset.Name,
            r.Asset.InternalTag,
            r.Asset.PublicCode,
            r.AssigneeUserId,
            r.AssigneeName,
            r.Department,
            r.AssignedAt,
            r.ReturnedAt,
            r.DeliveredByUserId,
            users.GetValueOrDefault(r.DeliveredByUserId)?.FullName,
            r.Notes,
            r.ReturnNotes)).ToList();
    }
}
