using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;

namespace Inventory.Domain.Entities;

public class Asset
{
    public Guid Id { get; set; }
    public string PublicCode { get; set; } = string.Empty;
    public string InternalTag { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
    public string? Brand { get; set; }
    public string? Model { get; set; }
    public string? SerialNumber { get; set; }
    public DateOnly? PurchaseDate { get; set; }
    public decimal? PurchaseCost { get; set; }
    public string? Supplier { get; set; }
    public AssetStatus Status { get; set; } = AssetStatus.Active;
    public Guid LocationId { get; set; }
    public string? Department { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public AssetCategory Category { get; set; } = null!;
    public Location Location { get; set; } = null!;
    public ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
    public ICollection<Warranty> Warranties { get; set; } = new List<Warranty>();
    public ICollection<MaintenancePlan> MaintenancePlans { get; set; } = new List<MaintenancePlan>();
    public ICollection<MaintenanceRecord> MaintenanceRecords { get; set; } = new List<MaintenanceRecord>();
    public ICollection<Attachment> Attachments { get; set; } = new List<Attachment>();

    public void EnsureCanBeAssigned()
    {
        if (Status is AssetStatus.Retired or AssetStatus.Lost)
        {
            throw new DomainException(
                $"No se puede asignar el activo '{InternalTag}' porque su estado actual es '{Status}'.");
        }
    }

    public void ChangeStatus(AssetStatus newStatus, DateTimeOffset utcNow)
    {
        Status = newStatus;
        UpdatedAt = utcNow;
    }
}

public class Assignment
{
    public Guid Id { get; set; }
    public Guid AssetId { get; set; }
    public Guid? AssigneeUserId { get; set; }
    public string AssigneeName { get; set; } = string.Empty;
    public string? Department { get; set; }
    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReturnedAt { get; set; }
    public Guid DeliveredByUserId { get; set; }
    public string? Notes { get; set; }
    public string? ReturnNotes { get; set; }

    public Asset Asset { get; set; } = null!;

    public void Return(string? returnNotes, DateTimeOffset returnedAt)
    {
        if (ReturnedAt.HasValue)
        {
            throw new ConflictException("La asignación ya fue cerrada previamente.");
        }

        if (returnedAt < AssignedAt)
        {
            throw new DomainException("La fecha de devolución no puede ser anterior a la asignación.");
        }

        ReturnedAt = returnedAt;
        ReturnNotes = returnNotes;
    }
}
