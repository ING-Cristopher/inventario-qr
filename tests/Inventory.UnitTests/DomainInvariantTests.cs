using Inventory.Domain.Entities;
using Inventory.Domain.Enums;
using Inventory.Domain.Exceptions;

namespace Inventory.UnitTests;

public sealed class DomainInvariantTests
{
    [Theory]
    [InlineData(AssetStatus.Active)]
    [InlineData(AssetStatus.InRepair)]
    public void EnsureCanBeAssigned_AllowsActiveAndInRepair(AssetStatus status)
    {
        var asset = new Asset { InternalTag = "EQ-1", Status = status };
        var exception = Record.Exception(() => asset.EnsureCanBeAssigned());
        Assert.Null(exception);
    }

    [Theory]
    [InlineData(AssetStatus.Retired)]
    [InlineData(AssetStatus.Lost)]
    public void EnsureCanBeAssigned_ThrowsDomainException_WhenRetiredOrLost(AssetStatus status)
    {
        var asset = new Asset { InternalTag = "EQ-2", Status = status };
        Assert.Throws<DomainException>(() => asset.EnsureCanBeAssigned());
    }

    [Fact]
    public void AssignmentReturn_ClosesOnce_AndThrowsConflictOnDoubleReturn()
    {
        var assignedAt = DateTimeOffset.UtcNow.AddDays(-3);
        var assignment = new Assignment
        {
            Id = Guid.NewGuid(),
            AssetId = Guid.NewGuid(),
            AssigneeName = "Marco Rivas",
            AssignedAt = assignedAt,
            DeliveredByUserId = Guid.NewGuid()
        };

        var returnTime = DateTimeOffset.UtcNow;
        assignment.Return("Devuelto en buen estado", returnTime);

        Assert.Equal(returnTime, assignment.ReturnedAt);
        Assert.Equal("Devuelto en buen estado", assignment.ReturnNotes);
        Assert.Throws<ConflictException>(() => assignment.Return("Segundo intento", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void AssignmentReturn_ThrowsDomainException_WhenReturnedBeforeAssigned()
    {
        var assignedAt = DateTimeOffset.UtcNow;
        var assignment = new Assignment
        {
            Id = Guid.NewGuid(),
            AssetId = Guid.NewGuid(),
            AssigneeName = "Laura Gómez",
            AssignedAt = assignedAt,
            DeliveredByUserId = Guid.NewGuid()
        };

        Assert.Throws<DomainException>(() => assignment.Return("Inválido", assignedAt.AddMinutes(-5)));
    }

    [Fact]
    public void WarrantySetDates_ThrowsDomainException_WhenEndBeforeStart()
    {
        var warranty = new Warranty { Provider = "Lenovo" };
        var start = new DateOnly(2026, 6, 1);

        Assert.Throws<DomainException>(() => warranty.SetDates(start, start.AddDays(-1)));

        warranty.SetDates(start, start.AddDays(365));
        Assert.Equal(start, warranty.StartDate);
        Assert.Equal(start.AddDays(365), warranty.EndDate);
    }

    [Fact]
    public void MaintenancePlanRecalculateNextDueDate_AddsIntervalDays()
    {
        var plan = new MaintenancePlan
        {
            Title = "Cambio de aceite",
            IntervalDays = 90,
            NextDueDate = new DateOnly(2026, 1, 1)
        };

        var completedOn = new DateOnly(2026, 3, 15);
        var next = plan.RecalculateNextDueDate(completedOn);

        Assert.Equal(completedOn.AddDays(90), next);
        Assert.Equal(next, plan.NextDueDate);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-15)]
    public void MaintenancePlanRecalculateNextDueDate_Throws_WhenIntervalNotPositive(int interval)
    {
        var plan = new MaintenancePlan { Title = "Inválido", IntervalDays = interval };
        Assert.Throws<DomainException>(() => plan.RecalculateNextDueDate(new DateOnly(2026, 3, 15)));
    }
}
