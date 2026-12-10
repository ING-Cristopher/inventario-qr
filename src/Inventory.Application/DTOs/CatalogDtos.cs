namespace Inventory.Application.DTOs;

public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize);

public record LocationDto(
    Guid Id,
    Guid? ParentId,
    string? ParentName,
    string Name,
    string Code,
    string? Description,
    DateTimeOffset CreatedAt);

public record CreateLocationRequest(
    Guid? ParentId,
    string Name,
    string Code,
    string? Description);

public record UpdateLocationRequest(
    Guid? ParentId,
    string Name,
    string Code,
    string? Description);

public record AssetCategoryDto(
    Guid Id,
    string Name,
    string? Description,
    int? DefaultMaintenanceDays,
    DateTimeOffset CreatedAt);

public record CreateAssetCategoryRequest(
    string Name,
    string? Description,
    int? DefaultMaintenanceDays);

public record UpdateAssetCategoryRequest(
    string Name,
    string? Description,
    int? DefaultMaintenanceDays);

public record UserSummaryDto(
    Guid Id,
    string Email,
    string FullName,
    string? Department,
    bool IsActive,
    IReadOnlyList<string> Roles);
