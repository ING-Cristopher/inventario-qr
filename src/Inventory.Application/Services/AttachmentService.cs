using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using Inventory.Domain.Entities;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Services;

public sealed class AttachmentService(
    IApplicationDbContext db,
    IFileValidator fileValidator,
    IFileStorage fileStorage,
    IUserDirectory userDirectory,
    ICurrentUserService currentUser,
    IAuditService audit)
{
    public async Task<AttachmentDto> UploadAsync(
        Guid assetId,
        Guid? maintenanceRecordId,
        Stream content,
        string fileName,
        string declaredContentType,
        long length,
        CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Usuario no autenticado.");

        if (!await db.Assets.AnyAsync(a => a.Id == assetId, ct))
        {
            throw new NotFoundException("Activo no encontrado.");
        }

        if (maintenanceRecordId.HasValue)
        {
            var validRecord = await db.MaintenanceRecords
                .AnyAsync(r => r.Id == maintenanceRecordId.Value && r.AssetId == assetId, ct);
            if (!validRecord)
            {
                throw new NotFoundException("El registro de mantenimiento no corresponde al activo indicado.");
            }
        }

        var validated = await fileValidator.ValidateAsync(content, fileName, declaredContentType, length, ct);
        var storageKey = await fileStorage.SaveAsync(content, validated.SafeExtension, ct);

        var entity = new Attachment
        {
            Id = Guid.NewGuid(),
            AssetId = assetId,
            MaintenanceRecordId = maintenanceRecordId,
            FileName = validated.SafeOriginalFileName,
            ContentType = validated.ContentType,
            SizeBytes = length,
            StorageKey = storageKey,
            UploadedByUserId = userId,
            UploadedAt = DateTimeOffset.UtcNow
        };

        db.Attachments.Add(entity);
        await db.SaveChangesAsync(ct);

        await audit.LogAsync(assetId, "AttachmentUploaded", nameof(Attachment), entity.Id.ToString(),
            new { entity.FileName, entity.ContentType, entity.SizeBytes }, ct);

        var users = await userDirectory.GetUsersMapAsync([userId], ct);
        return new AttachmentDto(
            entity.Id,
            entity.AssetId,
            entity.MaintenanceRecordId,
            entity.FileName,
            entity.ContentType,
            entity.SizeBytes,
            entity.UploadedByUserId,
            users.GetValueOrDefault(userId)?.FullName,
            entity.UploadedAt);
    }

    public async Task<(Attachment Metadata, Stream Content)> OpenDownloadAsync(Guid attachmentId, CancellationToken ct = default)
    {
        var meta = await db.Attachments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == attachmentId, ct)
            ?? throw new NotFoundException("Archivo adjunto no encontrado.");

        var stream = await fileStorage.OpenReadAsync(meta.StorageKey, ct);
        return (meta, stream);
    }

    public async Task DeleteAsync(Guid attachmentId, CancellationToken ct = default)
    {
        var entity = await db.Attachments.FirstOrDefaultAsync(a => a.Id == attachmentId, ct)
            ?? throw new NotFoundException("Archivo adjunto no encontrado.");

        var key = entity.StorageKey;
        var assetId = entity.AssetId;
        var fileName = entity.FileName;

        db.Attachments.Remove(entity);
        await db.SaveChangesAsync(ct);
        await fileStorage.DeleteAsync(key, ct);

        await audit.LogAsync(assetId, "AttachmentDeleted", nameof(Attachment), attachmentId.ToString(),
            new { fileName }, ct);
    }
}
