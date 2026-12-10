namespace Inventory.Domain.Enums;

public enum AssetStatus
{
    Active = 1,
    InRepair = 2,
    Retired = 3,
    Lost = 4
}

public enum MaintenanceType
{
    Preventive = 1,
    Corrective = 2
}

public enum NotificationType
{
    MaintenanceDue = 1,
    MaintenanceOverdue = 2,
    WarrantyExpiring = 3,
    WarrantyExpired = 4
}

public enum NotificationChannel
{
    InApp = 1,
    Email = 2
}

public enum NotificationStatus
{
    Pending = 1,
    Sent = 2,
    Failed = 3,
    Read = 4
}
