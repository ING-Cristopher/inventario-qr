using FluentValidation;
using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using Inventory.Domain.Entities;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Services;

public sealed class CatalogService(
    IApplicationDbContext db,
    IAuditService audit,
    IValidator<CreateLocationRequest> createLocationValidator,
    IValidator<UpdateLocationRequest> updateLocationValidator,
    IValidator<CreateAssetCategoryRequest> createCategoryValidator,
    IValidator<UpdateAssetCategoryRequest> updateCategoryValidator)
{
    public async Task<IReadOnlyList<LocationDto>> ListLocationsAsync(CancellationToken ct = default)
    {
        return await db.Locations
            .AsNoTracking()
            .OrderBy(l => l.Name)
            .Select(l => new LocationDto(
                l.Id,
                l.ParentId,
                l.Parent != null ? l.Parent.Name : null,
                l.Name,
                l.Code,
                l.Description,
                l.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<LocationDto> CreateLocationAsync(CreateLocationRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(createLocationValidator, request, ct);

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (await db.Locations.AnyAsync(l => l.Code == normalizedCode, ct))
        {
            throw new ConflictException($"Ya existe una ubicación con el código '{normalizedCode}'.");
        }

        string? parentName = null;
        if (request.ParentId.HasValue)
        {
            var parent = await db.Locations.AsNoTracking()
                .FirstOrDefaultAsync(l => l.Id == request.ParentId.Value, ct)
                ?? throw new NotFoundException("La ubicación padre especificada no existe.");
            parentName = parent.Name;
        }

        var entity = new Location
        {
            Id = Guid.NewGuid(),
            ParentId = request.ParentId,
            Name = request.Name.Trim(),
            Code = normalizedCode,
            Description = request.Description?.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.Locations.Add(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(null, "LocationCreated", nameof(Location), entity.Id.ToString(),
            new { entity.Name, entity.Code, entity.ParentId }, ct);

        return new LocationDto(entity.Id, entity.ParentId, parentName, entity.Name, entity.Code, entity.Description, entity.CreatedAt);
    }

    public async Task<LocationDto> UpdateLocationAsync(Guid id, UpdateLocationRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(updateLocationValidator, request, ct);

        var entity = await db.Locations.FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new NotFoundException("Ubicación no encontrada.");

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (await db.Locations.AnyAsync(l => l.Code == normalizedCode && l.Id != id, ct))
        {
            throw new ConflictException($"Ya existe otra ubicación con el código '{normalizedCode}'.");
        }

        string? parentName = null;
        if (request.ParentId.HasValue)
        {
            if (request.ParentId.Value == id)
            {
                throw new DomainException("Una ubicación no puede ser padre de sí misma.");
            }

            var allLocations = await db.Locations.AsNoTracking()
                .Select(l => new { l.Id, l.ParentId, l.Name })
                .ToDictionaryAsync(l => l.Id, ct);

            if (!allLocations.TryGetValue(request.ParentId.Value, out var parentInfo))
            {
                throw new NotFoundException("La ubicación padre especificada no existe.");
            }

            parentName = parentInfo.Name;

            Guid? cursor = request.ParentId.Value;
            var visited = new HashSet<Guid> { id };
            while (cursor.HasValue)
            {
                if (!visited.Add(cursor.Value))
                {
                    throw new DomainException("La jerarquía de ubicaciones generaría una referencia circular.");
                }

                cursor = allLocations.TryGetValue(cursor.Value, out var node) ? node.ParentId : null;
            }
        }

        entity.ParentId = request.ParentId;
        entity.Name = request.Name.Trim();
        entity.Code = normalizedCode;
        entity.Description = request.Description?.Trim();

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(null, "LocationUpdated", nameof(Location), entity.Id.ToString(),
            new { entity.Name, entity.Code, entity.ParentId }, ct);

        return new LocationDto(entity.Id, entity.ParentId, parentName, entity.Name, entity.Code, entity.Description, entity.CreatedAt);
    }

    public async Task DeleteLocationAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await db.Locations.FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new NotFoundException("Ubicación no encontrada.");

        if (await db.Locations.AnyAsync(l => l.ParentId == id, ct))
        {
            throw new ConflictException("No se puede eliminar la ubicación porque tiene sub-ubicaciones asociadas.");
        }

        if (await db.Assets.AnyAsync(a => a.LocationId == id, ct))
        {
            throw new ConflictException("No se puede eliminar la ubicación porque tiene activos asociados.");
        }

        db.Locations.Remove(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(null, "LocationDeleted", nameof(Location), id.ToString(), new { entity.Name, entity.Code }, ct);
    }

    public async Task<IReadOnlyList<AssetCategoryDto>> ListCategoriesAsync(CancellationToken ct = default)
    {
        return await db.AssetCategories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new AssetCategoryDto(c.Id, c.Name, c.Description, c.DefaultMaintenanceDays, c.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<AssetCategoryDto> CreateCategoryAsync(CreateAssetCategoryRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(createCategoryValidator, request, ct);

        var name = request.Name.Trim();
        if (await db.AssetCategories.AnyAsync(c => c.Name.ToLower() == name.ToLower(), ct))
        {
            throw new ConflictException($"Ya existe una categoría llamada '{name}'.");
        }

        var entity = new AssetCategory
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = request.Description?.Trim(),
            DefaultMaintenanceDays = request.DefaultMaintenanceDays,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.AssetCategories.Add(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(null, "CategoryCreated", nameof(AssetCategory), entity.Id.ToString(),
            new { entity.Name, entity.DefaultMaintenanceDays }, ct);

        return new AssetCategoryDto(entity.Id, entity.Name, entity.Description, entity.DefaultMaintenanceDays, entity.CreatedAt);
    }

    public async Task<AssetCategoryDto> UpdateCategoryAsync(Guid id, UpdateAssetCategoryRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(updateCategoryValidator, request, ct);

        var entity = await db.AssetCategories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Categoría no encontrada.");

        var name = request.Name.Trim();
        if (await db.AssetCategories.AnyAsync(c => c.Name.ToLower() == name.ToLower() && c.Id != id, ct))
        {
            throw new ConflictException($"Ya existe otra categoría llamada '{name}'.");
        }

        entity.Name = name;
        entity.Description = request.Description?.Trim();
        entity.DefaultMaintenanceDays = request.DefaultMaintenanceDays;

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(null, "CategoryUpdated", nameof(AssetCategory), entity.Id.ToString(),
            new { entity.Name, entity.DefaultMaintenanceDays }, ct);

        return new AssetCategoryDto(entity.Id, entity.Name, entity.Description, entity.DefaultMaintenanceDays, entity.CreatedAt);
    }

    public async Task DeleteCategoryAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await db.AssetCategories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Categoría no encontrada.");

        if (await db.Assets.AnyAsync(a => a.CategoryId == id, ct))
        {
            throw new ConflictException("No se puede eliminar la categoría porque tiene activos asociados.");
        }

        db.AssetCategories.Remove(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(null, "CategoryDeleted", nameof(AssetCategory), id.ToString(), new { entity.Name }, ct);
    }
}
