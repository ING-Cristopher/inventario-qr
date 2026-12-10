using Inventory.Domain.Enums;

namespace Inventory.Application.DTOs;

public record AssignmentDto(
    Guid Id,
    Guid AssetId,
    string AssetName,
    string AssetInternalTag,
    string AssetPublicCode,
    Guid? AssigneeUserId,
    string AssigneeName,
    string? Department,
    DateTimeOffset AssignedAt,
    DateTimeOffset? ReturnedAt,
    Guid DeliveredByUserId,
    string? DeliveredByName,
    string? Notes,
    string? ReturnNotes);

public record AssignAssetRequest(
    Guid? AssigneeUserId,
    string? AssigneeName,
    string? Department,
    string? Notes);

public record ReturnAssetRequest(
    string? ReturnNotes);

public record WarrantyDto(
    Guid Id,
    Guid AssetId,
    string Provider,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Terms,
    DateTimeOffset CreatedAt);

public record CreateWarrantyRequest(
    string Provider,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Terms);

public record UpdateWarrantyRequest(
    string Provider,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Terms);

public record MaintenancePlanDto(
    Guid Id,
    Guid AssetId,
    string Title,
    string? Description,
    int IntervalDays,
    DateOnly NextDueDate,
    Guid? ResponsibleUserId,
    string? ResponsibleUserName,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateMaintenancePlanRequest(
    string Title,
    string? Description,
    int IntervalDays,
    DateOnly NextDueDate,
    Guid? ResponsibleUserId,
    bool IsActive = true);

public record UpdateMaintenancePlanRequest(
    string Title,
    string? Description,
    int IntervalDays,
    DateOnly NextDueDate,
    Guid? ResponsibleUserId,
    bool IsActive);

public record MaintenanceRecordDto(
    Guid Id,
    Guid AssetId,
    Guid? MaintenancePlanId,
    string? MaintenancePlanTitle,
    MaintenanceType Type,
    DateTimeOffset PerformedAt,
    Guid TechnicianUserId,
    string? TechnicianName,
    string Description,
    decimal? Cost,
    string? PartsUsed,
    DateOnly? NextDueDateCalculated,
    DateTimeOffset CreatedAt);

public record CreateMaintenanceRecordRequest(
    Guid? MaintenancePlanId,
    MaintenanceType Type,
    DateTimeOffset? PerformedAt,
    string Description,
    decimal? Cost,
    string? PartsUsed,
    AssetStatus? NewAssetStatus);

public record AttachmentDto(
    Guid Id,
    Guid AssetId,
    Guid? MaintenanceRecordId,
    string FileName,
    string ContentType,
    long SizeBytes,
    Guid UploadedByUserId,
    string? UploadedByName,
    DateTimeOffset UploadedAt);

public record ValidatedFileResult(
    string SafeExtension,
    string ContentType,
    string SafeOriginalFileName);

public record DashboardSummaryDto(
    int TotalAssets,
    int ActiveAssets,
    int InRepairAssets,
    int RetiredOrLostAssets,
    int AssignedAssets,
    int OverdueMaintenances,
    int DueSoonMaintenances,
    int ExpiringWarranties,
    int UnreadNotifications,
    IReadOnlyList<UpcomingItemDto> UpcomingItems);

public record UpcomingItemDto(
    string Kind,
    Guid EntityId,
    Guid AssetId,
    string AssetName,
    string AssetInternalTag,
    string AssetPublicCode,
    string Title,
    DateOnly DueDate,
    int DaysRemaining);

public record NotificationDto(
    Guid Id,
    Guid? AssetId,
    string? AssetName,
    string? AssetPublicCode,
    NotificationType Type,
    NotificationChannel Channel,
    string Title,
    string Message,
    NotificationStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? ReadAt);

public record AuditLogDto(
    Guid Id,
    Guid? AssetId,
    Guid? UserId,
    string? UserEmail,
    string Action,
    string EntityName,
    string EntityId,
    string ChangesJson,
    string? IpAddress,
    DateTimeOffset CreatedAt);

public record AlertEvaluationResultDto(
    int NotificationsCreated,
    int EmailsSent,
    int EmailsFailed);
