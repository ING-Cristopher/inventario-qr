using System.Globalization;
using System.Text;
using FluentValidation;
using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using Inventory.Domain.Entities;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Services;

public sealed class AssetService(
    IApplicationDbContext db,
    IUserDirectory userDirectory,
    IPublicCodeGenerator codeGenerator,
    IQrCodeService qrCodeService,
    IFileStorage fileStorage,
    IAuditService audit,
    IAppOptions appOptions,
    IValidator<CreateAssetRequest> createValidator,
    IValidator<UpdateAssetRequest> updateValidator)
{
    public async Task<PagedResult<AssetListItemDto>> ListAsync(AssetQueryFilter filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        var query = BuildFilteredQuery(filter);
        var total = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(a => a.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AssetListItemDto(
                a.Id,
                a.PublicCode,
                a.InternalTag,
                a.Name,
                a.CategoryId,
                a.Category.Name,
                a.Brand,
                a.Model,
                a.Status,
                a.LocationId,
                a.Location.Name,
                a.Department,
                a.Assignments.Where(asg => asg.ReturnedAt == null).Select(asg => asg.AssigneeName).FirstOrDefault(),
                a.MaintenancePlans.Where(p => p.IsActive).OrderBy(p => p.NextDueDate).Select(p => (DateOnly?)p.NextDueDate).FirstOrDefault(),
                a.Warranties.OrderByDescending(w => w.EndDate).Select(w => (DateOnly?)w.EndDate).FirstOrDefault()))
            .ToListAsync(ct);

        return new PagedResult<AssetListItemDto>(items, total, page, pageSize);
    }

    public async Task<AssetDetailDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var asset = await db.Assets
            .AsNoTracking()
            .Include(a => a.Category)
            .Include(a => a.Location)
            .FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("Activo no encontrado.");

        return await MapDetailAsync(asset, ct);
    }

    public async Task<AssetDetailDto> GetByPublicCodeAsync(string publicCode, CancellationToken ct = default)
    {
        var normalized = publicCode.Trim().ToUpperInvariant();
        var asset = await db.Assets
            .AsNoTracking()
            .Include(a => a.Category)
            .Include(a => a.Location)
            .FirstOrDefaultAsync(a => a.PublicCode == normalized, ct)
            ?? throw new NotFoundException("Activo no encontrado.");

        return await MapDetailAsync(asset, ct);
    }

    public async Task<PublicAssetDto> GetPublicByCodeAsync(string publicCode, CancellationToken ct = default)
    {
        var normalized = publicCode.Trim().ToUpperInvariant();
        var asset = await db.Assets.AsNoTracking()
            .Where(a => a.PublicCode == normalized)
            .Select(a => new PublicAssetDto(
                a.PublicCode,
                a.InternalTag,
                a.Name,
                a.Status,
                "Equipo propiedad de la empresa. Si lo encontró, por favor entréguelo en recepción o contacte al área de Mantenimiento."))
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Código QR de activo no encontrado.");

        return asset;
    }

    public async Task<AssetDetailDto> CreateAsync(CreateAssetRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(createValidator, request, ct);

        var internalTag = request.InternalTag.Trim().ToUpperInvariant();
        if (await db.Assets.AnyAsync(a => a.InternalTag == internalTag, ct))
        {
            throw new ConflictException($"Ya existe un activo con la etiqueta interna '{internalTag}'.");
        }

        if (!await db.AssetCategories.AnyAsync(c => c.Id == request.CategoryId, ct))
        {
            throw new NotFoundException("Categoría no encontrada.");
        }

        if (!await db.Locations.AnyAsync(l => l.Id == request.LocationId, ct))
        {
            throw new NotFoundException("Ubicación no encontrada.");
        }

        var publicCode = await GenerateUniquePublicCodeAsync(ct);
        var now = DateTimeOffset.UtcNow;

        var entity = new Asset
        {
            Id = Guid.NewGuid(),
            PublicCode = publicCode,
            InternalTag = internalTag,
            Name = request.Name.Trim(),
            CategoryId = request.CategoryId,
            Brand = request.Brand?.Trim(),
            Model = request.Model?.Trim(),
            SerialNumber = request.SerialNumber?.Trim(),
            PurchaseDate = request.PurchaseDate,
            PurchaseCost = request.PurchaseCost,
            Supplier = request.Supplier?.Trim(),
            Status = request.Status,
            LocationId = request.LocationId,
            Department = request.Department?.Trim(),
            Notes = request.Notes?.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Assets.Add(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(entity.Id, "AssetCreated", nameof(Asset), entity.Id.ToString(),
            new { entity.PublicCode, entity.InternalTag, entity.Name, entity.Status }, ct);

        return await GetByIdAsync(entity.Id, ct);
    }

    public async Task<AssetDetailDto> UpdateAsync(Guid id, UpdateAssetRequest request, CancellationToken ct = default)
    {
        await ValidationHelper.ValidateOrThrowAsync(updateValidator, request, ct);

        var entity = await db.Assets.FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("Activo no encontrado.");

        var internalTag = request.InternalTag.Trim().ToUpperInvariant();
        if (await db.Assets.AnyAsync(a => a.InternalTag == internalTag && a.Id != id, ct))
        {
            throw new ConflictException($"Ya existe otro activo con la etiqueta interna '{internalTag}'.");
        }

        if (!await db.AssetCategories.AnyAsync(c => c.Id == request.CategoryId, ct))
        {
            throw new NotFoundException("Categoría no encontrada.");
        }

        if (!await db.Locations.AnyAsync(l => l.Id == request.LocationId, ct))
        {
            throw new NotFoundException("Ubicación no encontrada.");
        }

        var previous = new
        {
            entity.InternalTag,
            entity.Name,
            entity.CategoryId,
            entity.LocationId,
            entity.Status,
            entity.Department
        };

        entity.InternalTag = internalTag;
        entity.Name = request.Name.Trim();
        entity.CategoryId = request.CategoryId;
        entity.Brand = request.Brand?.Trim();
        entity.Model = request.Model?.Trim();
        entity.SerialNumber = request.SerialNumber?.Trim();
        entity.PurchaseDate = request.PurchaseDate;
        entity.PurchaseCost = request.PurchaseCost;
        entity.Supplier = request.Supplier?.Trim();
        entity.ChangeStatus(request.Status, DateTimeOffset.UtcNow);
        entity.LocationId = request.LocationId;
        entity.Department = request.Department?.Trim();
        entity.Notes = request.Notes?.Trim();

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(entity.Id, "AssetUpdated", nameof(Asset), entity.Id.ToString(),
            new { Before = previous, After = new { entity.InternalTag, entity.Name, entity.CategoryId, entity.LocationId, entity.Status, entity.Department } }, ct);

        return await GetByIdAsync(entity.Id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await db.Assets
            .Include(a => a.Attachments)
            .FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("Activo no encontrado.");

        var storageKeys = entity.Attachments.Select(x => x.StorageKey).ToList();

        db.Assets.Remove(entity);
        await db.SaveChangesAsync(ct);

        foreach (var key in storageKeys)
        {
            await fileStorage.DeleteAsync(key, ct);
        }

        await audit.LogAsync(null, "AssetDeleted", nameof(Asset), id.ToString(),
            new { entity.PublicCode, entity.InternalTag, entity.Name }, ct);
    }

    public async Task<byte[]> GenerateQrPngAsync(Guid id, CancellationToken ct = default)
    {
        var publicCode = await db.Assets.AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => a.PublicCode)
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Activo no encontrado.");

        return qrCodeService.GeneratePng(BuildQrUrl(publicCode));
    }

    public async Task<string> GenerateQrSvgAsync(Guid id, CancellationToken ct = default)
    {
        var publicCode = await db.Assets.AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => a.PublicCode)
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Activo no encontrado.");

        return qrCodeService.GenerateSvg(BuildQrUrl(publicCode));
    }

    public async Task<byte[]> GenerateQrBatchPdfAsync(QrBatchRequest request, CancellationToken ct = default)
    {
        if (request.AssetIds is null || request.AssetIds.Count == 0)
        {
            throw new ValidationAppException("Debe seleccionar al menos un activo para generar etiquetas.",
                new Dictionary<string, string[]> { ["assetIds"] = ["Seleccione al menos un activo."] });
        }

        var distinctIds = request.AssetIds.Distinct().Take(200).ToList();
        var rows = await db.Assets.AsNoTracking()
            .Where(a => distinctIds.Contains(a.Id))
            .OrderBy(a => a.InternalTag)
            .Select(a => new
            {
                a.Name,
                a.InternalTag,
                a.PublicCode,
                LocationName = a.Location.Name
            })
            .ToListAsync(ct);

        var items = rows
            .Select(a => new QrLabelItemDto(
                a.Name,
                a.InternalTag,
                a.PublicCode,
                a.LocationName,
                BuildQrUrl(a.PublicCode)))
            .ToList();

        if (items.Count == 0)
        {
            throw new NotFoundException("No se encontraron activos para los IDs indicados.");
        }

        return qrCodeService.GenerateLabelsPdf(items);
    }

    public async Task<CsvImportResultDto> ImportCsvAsync(Stream csvStream, CancellationToken ct = default)
    {
        using var reader = new StreamReader(csvStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var headerLine = await reader.ReadLineAsync(ct);
        if (string.IsNullOrWhiteSpace(headerLine))
        {
            throw new ValidationAppException("El archivo CSV está vacío.",
                new Dictionary<string, string[]> { ["file"] = ["El archivo CSV no contiene cabecera."] });
        }

        var categories = await db.AssetCategories.AsNoTracking().ToListAsync(ct);
        var locations = await db.Locations.AsNoTracking().ToListAsync(ct);
        var existingTags = (await db.Assets.AsNoTracking().Select(a => a.InternalTag).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var errors = new List<CsvImportErrorDto>();
        var toInsert = new List<Asset>();
        var seenTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rowNumber = 1;
        var totalRows = 0;

        while (await reader.ReadLineAsync(ct) is { } line)
        {
            rowNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            totalRows++;

            var cols = ParseCsvLine(line);
            if (cols.Count < 4)
            {
                errors.Add(new CsvImportErrorDto(rowNumber, "Columnas insuficientes. Se requiere: InternalTag,Name,CategoryName,LocationCode."));
                continue;
            }

            var tag = cols[0].Trim().ToUpperInvariant();
            var name = cols[1].Trim();
            var categoryName = cols[2].Trim();
            var locationCode = cols[3].Trim().ToUpperInvariant();

            if (string.IsNullOrWhiteSpace(tag) || string.IsNullOrWhiteSpace(name))
            {
                errors.Add(new CsvImportErrorDto(rowNumber, "InternalTag y Name son obligatorios."));
                continue;
            }

            if (existingTags.Contains(tag) || !seenTags.Add(tag))
            {
                errors.Add(new CsvImportErrorDto(rowNumber, $"La etiqueta interna '{tag}' está duplicada."));
                continue;
            }

            var category = categories.FirstOrDefault(c => c.Name.Equals(categoryName, StringComparison.OrdinalIgnoreCase));
            if (category is null)
            {
                errors.Add(new CsvImportErrorDto(rowNumber, $"Categoría '{categoryName}' no encontrada."));
                continue;
            }

            var location = locations.FirstOrDefault(l => l.Code.Equals(locationCode, StringComparison.OrdinalIgnoreCase));
            if (location is null)
            {
                errors.Add(new CsvImportErrorDto(rowNumber, $"Código de ubicación '{locationCode}' no encontrado."));
                continue;
            }

            DateOnly? purchaseDate = null;
            if (cols.Count > 7 && !string.IsNullOrWhiteSpace(cols[7]))
            {
                if (!DateOnly.TryParse(cols[7].Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
                {
                    errors.Add(new CsvImportErrorDto(rowNumber, $"Fecha de compra inválida '{cols[7]}' (use YYYY-MM-DD)."));
                    continue;
                }
                purchaseDate = parsedDate;
            }

            decimal? purchaseCost = null;
            if (cols.Count > 8 && !string.IsNullOrWhiteSpace(cols[8]))
            {
                if (!decimal.TryParse(cols[8].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedCost) || parsedCost < 0)
                {
                    errors.Add(new CsvImportErrorDto(rowNumber, $"Costo inválido '{cols[8]}'."));
                    continue;
                }
                purchaseCost = parsedCost;
            }

            var now = DateTimeOffset.UtcNow;
            var publicCode = await GenerateUniquePublicCodeAsync(ct);
            toInsert.Add(new Asset
            {
                Id = Guid.NewGuid(),
                PublicCode = publicCode,
                InternalTag = tag,
                Name = name,
                CategoryId = category.Id,
                LocationId = location.Id,
                Brand = cols.Count > 4 ? NullIfWhiteSpace(cols[4]) : null,
                Model = cols.Count > 5 ? NullIfWhiteSpace(cols[5]) : null,
                SerialNumber = cols.Count > 6 ? NullIfWhiteSpace(cols[6]) : null,
                PurchaseDate = purchaseDate,
                PurchaseCost = purchaseCost,
                Supplier = cols.Count > 9 ? NullIfWhiteSpace(cols[9]) : null,
                Department = cols.Count > 10 ? NullIfWhiteSpace(cols[10]) : null,
                Notes = cols.Count > 11 ? NullIfWhiteSpace(cols[11]) : null,
                Status = AssetStatus.Active,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        if (toInsert.Count > 0)
        {
            db.Assets.AddRange(toInsert);
            await db.SaveChangesAsync(ct);
            await audit.LogAsync(null, "AssetsImportedCsv", nameof(Asset), "batch",
                new { TotalRows = totalRows, CreatedCount = toInsert.Count, ErrorCount = errors.Count }, ct);
        }

        return new CsvImportResultDto(totalRows, toInsert.Count, errors);
    }

    public async Task<byte[]> ExportCsvAsync(AssetQueryFilter filter, CancellationToken ct = default)
    {
        var items = await BuildFilteredQuery(filter)
            .Include(a => a.Category)
            .Include(a => a.Location)
            .Include(a => a.Assignments.Where(asg => asg.ReturnedAt == null))
            .OrderBy(a => a.InternalTag)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("InternalTag,PublicCode,Name,Category,LocationCode,LocationName,Brand,Model,SerialNumber,Status,Department,CurrentAssignee,PurchaseDate,PurchaseCost");
        foreach (var a in items)
        {
            var assignee = a.Assignments.FirstOrDefault()?.AssigneeName ?? string.Empty;
            var row = string.Join(",",
                EscapeCsv(a.InternalTag),
                EscapeCsv(a.PublicCode),
                EscapeCsv(a.Name),
                EscapeCsv(a.Category.Name),
                EscapeCsv(a.Location.Code),
                EscapeCsv(a.Location.Name),
                EscapeCsv(a.Brand),
                EscapeCsv(a.Model),
                EscapeCsv(a.SerialNumber),
                EscapeCsv(a.Status.ToString()),
                EscapeCsv(a.Department),
                EscapeCsv(assignee),
                EscapeCsv(a.PurchaseDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                EscapeCsv(a.PurchaseCost?.ToString(CultureInfo.InvariantCulture)));
            sb.AppendLine(row);
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        return [.. preamble, .. body];
    }

    private IQueryable<Asset> BuildFilteredQuery(AssetQueryFilter filter)
    {
        var query = db.Assets.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var term = filter.Q.Trim().ToLowerInvariant();
            query = query.Where(a =>
                a.InternalTag.ToLower().Contains(term) ||
                a.PublicCode.ToLower().Contains(term) ||
                a.Name.ToLower().Contains(term) ||
                (a.Brand != null && a.Brand.ToLower().Contains(term)) ||
                (a.Model != null && a.Model.ToLower().Contains(term)) ||
                (a.SerialNumber != null && a.SerialNumber.ToLower().Contains(term)) ||
                (a.Department != null && a.Department.ToLower().Contains(term)));
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(a => a.Status == filter.Status.Value);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(a => a.CategoryId == filter.CategoryId.Value);
        }

        if (filter.LocationId.HasValue)
        {
            query = query.Where(a => a.LocationId == filter.LocationId.Value);
        }

        return query;
    }

    private async Task<AssetDetailDto> MapDetailAsync(Asset a, CancellationToken ct)
    {
        var assignments = await db.Assignments.AsNoTracking()
            .Where(x => x.AssetId == a.Id)
            .OrderByDescending(x => x.AssignedAt)
            .ToListAsync(ct);

        var warranties = await db.Warranties.AsNoTracking()
            .Where(x => x.AssetId == a.Id)
            .OrderByDescending(x => x.EndDate)
            .ToListAsync(ct);

        var plans = await db.MaintenancePlans.AsNoTracking()
            .Where(x => x.AssetId == a.Id)
            .OrderBy(x => x.NextDueDate)
            .ToListAsync(ct);

        var records = await db.MaintenanceRecords.AsNoTracking()
            .Where(x => x.AssetId == a.Id)
            .OrderByDescending(x => x.PerformedAt)
            .ToListAsync(ct);

        var attachments = await db.Attachments.AsNoTracking()
            .Where(x => x.AssetId == a.Id)
            .OrderByDescending(x => x.UploadedAt)
            .ToListAsync(ct);

        var userIds = new HashSet<Guid>();
        foreach (var asg in assignments)
        {
            userIds.Add(asg.DeliveredByUserId);
            if (asg.AssigneeUserId.HasValue) userIds.Add(asg.AssigneeUserId.Value);
        }
        foreach (var p in plans)
        {
            if (p.ResponsibleUserId.HasValue) userIds.Add(p.ResponsibleUserId.Value);
        }
        foreach (var r in records) userIds.Add(r.TechnicianUserId);
        foreach (var att in attachments) userIds.Add(att.UploadedByUserId);

        var users = await userDirectory.GetUsersMapAsync(userIds, ct);

        var activeAsg = assignments.FirstOrDefault(x => x.ReturnedAt == null);
        AssignmentDto? currentAssignment = activeAsg is null ? null : new AssignmentDto(
            activeAsg.Id,
            a.Id,
            a.Name,
            a.InternalTag,
            a.PublicCode,
            activeAsg.AssigneeUserId,
            activeAsg.AssigneeName,
            activeAsg.Department,
            activeAsg.AssignedAt,
            activeAsg.ReturnedAt,
            activeAsg.DeliveredByUserId,
            users.GetValueOrDefault(activeAsg.DeliveredByUserId)?.FullName,
            activeAsg.Notes,
            activeAsg.ReturnNotes);

        var planTitles = plans.ToDictionary(p => p.Id, p => p.Title);

        return new AssetDetailDto(
            a.Id,
            a.PublicCode,
            a.InternalTag,
            a.Name,
            a.CategoryId,
            a.Category.Name,
            a.Brand,
            a.Model,
            a.SerialNumber,
            a.PurchaseDate,
            a.PurchaseCost,
            a.Supplier,
            a.Status,
            a.LocationId,
            a.Location.Name,
            a.Department,
            a.Notes,
            BuildQrUrl(a.PublicCode),
            a.CreatedAt,
            a.UpdatedAt,
            currentAssignment,
            warranties.Select(w => new WarrantyDto(w.Id, w.AssetId, w.Provider, w.StartDate, w.EndDate, w.Terms, w.CreatedAt)).ToList(),
            plans.Select(p => new MaintenancePlanDto(
                p.Id,
                p.AssetId,
                p.Title,
                p.Description,
                p.IntervalDays,
                p.NextDueDate,
                p.ResponsibleUserId,
                p.ResponsibleUserId.HasValue ? users.GetValueOrDefault(p.ResponsibleUserId.Value)?.FullName : null,
                p.IsActive,
                p.CreatedAt,
                p.UpdatedAt)).ToList(),
            records.Select(r => new MaintenanceRecordDto(
                r.Id,
                r.AssetId,
                r.MaintenancePlanId,
                r.MaintenancePlanId.HasValue ? planTitles.GetValueOrDefault(r.MaintenancePlanId.Value) : null,
                r.Type,
                r.PerformedAt,
                r.TechnicianUserId,
                users.GetValueOrDefault(r.TechnicianUserId)?.FullName,
                r.Description,
                r.Cost,
                r.PartsUsed,
                r.NextDueDateCalculated,
                r.CreatedAt)).ToList(),
            attachments.Select(att => new AttachmentDto(
                att.Id,
                att.AssetId,
                att.MaintenanceRecordId,
                att.FileName,
                att.ContentType,
                att.SizeBytes,
                att.UploadedByUserId,
                users.GetValueOrDefault(att.UploadedByUserId)?.FullName,
                att.UploadedAt)).ToList());
    }

    private async Task<string> GenerateUniquePublicCodeAsync(CancellationToken ct)
    {
        for (var i = 0; i < 10; i++)
        {
            var code = codeGenerator.Generate(12);
            if (!await db.Assets.AnyAsync(a => a.PublicCode == code, ct))
            {
                return code;
            }
        }

        throw new InvalidOperationException("No fue posible generar un código QR público único.");
    }

    private string BuildQrUrl(string publicCode) => $"{appOptions.PublicBaseUrl.TrimEnd('/')}/a/{publicCode}";

    private static string? NullIfWhiteSpace(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                result.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        result.Add(current.ToString());
        return result;
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var sanitized = value;
        if (sanitized[0] is '=' or '+' or '-' or '@')
        {
            sanitized = "'" + sanitized;
        }
        if (sanitized.Contains(',') || sanitized.Contains('"') || sanitized.Contains('\n') || sanitized.Contains('\r'))
        {
            return $"\"{sanitized.Replace("\"", "\"\"")}\"";
        }
        return sanitized;
    }
}
