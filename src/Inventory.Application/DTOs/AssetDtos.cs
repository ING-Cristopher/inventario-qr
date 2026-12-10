using Inventory.Domain.Enums;

namespace Inventory.Application.DTOs;

public record AssetQueryFilter(
    string? Q = null,
    AssetStatus? Status = null,
    Guid? CategoryId = null,
    Guid? LocationId = null,
    int Page = 1,
    int PageSize = 20);

public record AssetListItemDto(
    Guid Id,
    string PublicCode,
    string InternalTag,
    string Name,
    Guid CategoryId,
    string CategoryName,
    string? Brand,
    string? Model,
    AssetStatus Status,
    Guid LocationId,
    string LocationName,
    string? Department,
    string? CurrentAssigneeName,
    DateOnly? NextMaintenanceDueDate,
    DateOnly? WarrantyEndDate);

public record AssetDetailDto(
    Guid Id,
    string PublicCode,
    string InternalTag,
    string Name,
    Guid CategoryId,
    string CategoryName,
    string? Brand,
    string? Model,
    string? SerialNumber,
    DateOnly? PurchaseDate,
    decimal? PurchaseCost,
    string? Supplier,
    AssetStatus Status,
    Guid LocationId,
    string LocationName,
    string? Department,
    string? Notes,
    string QrUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    AssignmentDto? CurrentAssignment,
    IReadOnlyList<WarrantyDto> Warranties,
    IReadOnlyList<MaintenancePlanDto> MaintenancePlans,
    IReadOnlyList<MaintenanceRecordDto> MaintenanceRecords,
    IReadOnlyList<AttachmentDto> Attachments);

public record PublicAssetDto(
    string PublicCode,
    string InternalTag,
    string Name,
    AssetStatus Status,
    string ContactNotice);

public record CreateAssetRequest(
    string InternalTag,
    string Name,
    Guid CategoryId,
    string? Brand,
    string? Model,
    string? SerialNumber,
    DateOnly? PurchaseDate,
    decimal? PurchaseCost,
    string? Supplier,
    AssetStatus Status,
    Guid LocationId,
    string? Department,
    string? Notes);

public record UpdateAssetRequest(
    string InternalTag,
    string Name,
    Guid CategoryId,
    string? Brand,
    string? Model,
    string? SerialNumber,
    DateOnly? PurchaseDate,
    decimal? PurchaseCost,
    string? Supplier,
    AssetStatus Status,
    Guid LocationId,
    string? Department,
    string? Notes);

public record QrBatchRequest(IReadOnlyList<Guid> AssetIds);

public record QrLabelItemDto(
    string Name,
    string InternalTag,
    string PublicCode,
    string LocationName,
    string QrUrl);

public record CsvImportErrorDto(int RowNumber, string Error);

public record CsvImportResultDto(
    int TotalRows,
    int CreatedCount,
    IReadOnlyList<CsvImportErrorDto> Errors);
