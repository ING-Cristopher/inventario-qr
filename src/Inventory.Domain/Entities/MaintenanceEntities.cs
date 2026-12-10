using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;

namespace Inventory.Domain.Entities;

public class Warranty
{
    public Guid Id { get; set; }
    public Guid AssetId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? Terms { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Asset Asset { get; set; } = null!;

    public void SetDates(DateOnly startDate, DateOnly endDate)
    {
        if (endDate < startDate)
        {
            throw new DomainException("La fecha de fin de garantía no puede ser menor a la fecha de inicio.");
        }

        StartDate = startDate;
        EndDate = endDate;
    }
}

public class MaintenancePlan
{
    public Guid Id { get; set; }
    public Guid AssetId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int IntervalDays { get; set; }
    public DateOnly NextDueDate { get; set; }
    public Guid? ResponsibleUserId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Asset Asset { get; set; } = null!;
    public ICollection<MaintenanceRecord> Records { get; set; } = new List<MaintenanceRecord>();

    public DateOnly RecalculateNextDueDate(DateOnly completedOn)
    {
        if (IntervalDays <= 0)
        {
            throw new DomainException("El intervalo del plan de mantenimiento debe ser mayor que cero días.");
        }

        NextDueDate = completedOn.AddDays(IntervalDays);
        UpdatedAt = DateTimeOffset.UtcNow;
        return NextDueDate;
    }
}

public class MaintenanceRecord
{
    public Guid Id { get; set; }
    public Guid AssetId { get; set; }
    public Guid? MaintenancePlanId { get; set; }
    public MaintenanceType Type { get; set; }
    public DateTimeOffset PerformedAt { get; set; } = DateTimeOffset.UtcNow;
    public Guid TechnicianUserId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal? Cost { get; set; }
    public string? PartsUsed { get; set; }
    public DateOnly? NextDueDateCalculated { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Asset Asset { get; set; } = null!;
    public MaintenancePlan? MaintenancePlan { get; set; }
    public ICollection<Attachment> Attachments { get; set; } = new List<Attachment>();
}

public class Attachment
{
    public Guid Id { get; set; }
    public Guid AssetId { get; set; }
    public Guid? MaintenanceRecordId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    public Guid UploadedByUserId { get; set; }
    public DateTimeOffset UploadedAt { get; set; } = DateTimeOffset.UtcNow;

    public Asset Asset { get; set; } = null!;
    public MaintenanceRecord? MaintenanceRecord { get; set; }
}
