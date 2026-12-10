using FluentValidation;
using Inventory.Application.DTOs;

namespace Inventory.Application.Validators;

public sealed class CreateLocationRequestValidator : AbstractValidator<CreateLocationRequest>
{
    public CreateLocationRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40).Matches("^[A-Za-z0-9_-]+$")
            .WithMessage("El código solo puede contener letras, números, guiones y guion bajo.");
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public sealed class UpdateLocationRequestValidator : AbstractValidator<UpdateLocationRequest>
{
    public UpdateLocationRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40).Matches("^[A-Za-z0-9_-]+$");
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public sealed class CreateAssetCategoryRequestValidator : AbstractValidator<CreateAssetCategoryRequest>
{
    public CreateAssetCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.DefaultMaintenanceDays).GreaterThan(0).When(x => x.DefaultMaintenanceDays.HasValue);
    }
}

public sealed class UpdateAssetCategoryRequestValidator : AbstractValidator<UpdateAssetCategoryRequest>
{
    public UpdateAssetCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.DefaultMaintenanceDays).GreaterThan(0).When(x => x.DefaultMaintenanceDays.HasValue);
    }
}

public sealed class CreateAssetRequestValidator : AbstractValidator<CreateAssetRequest>
{
    public CreateAssetRequestValidator()
    {
        RuleFor(x => x.InternalTag).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.Brand).MaximumLength(100);
        RuleFor(x => x.Model).MaximumLength(100);
        RuleFor(x => x.SerialNumber).MaximumLength(120);
        RuleFor(x => x.Supplier).MaximumLength(150);
        RuleFor(x => x.Department).MaximumLength(120);
        RuleFor(x => x.PurchaseCost).GreaterThanOrEqualTo(0).When(x => x.PurchaseCost.HasValue);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class UpdateAssetRequestValidator : AbstractValidator<UpdateAssetRequest>
{
    public UpdateAssetRequestValidator()
    {
        RuleFor(x => x.InternalTag).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.LocationId).NotEmpty();
        RuleFor(x => x.Brand).MaximumLength(100);
        RuleFor(x => x.Model).MaximumLength(100);
        RuleFor(x => x.SerialNumber).MaximumLength(120);
        RuleFor(x => x.Supplier).MaximumLength(150);
        RuleFor(x => x.Department).MaximumLength(120);
        RuleFor(x => x.PurchaseCost).GreaterThanOrEqualTo(0).When(x => x.PurchaseCost.HasValue);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class AssignAssetRequestValidator : AbstractValidator<AssignAssetRequest>
{
    public AssignAssetRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => x.AssigneeUserId.HasValue || !string.IsNullOrWhiteSpace(x.AssigneeName))
            .WithMessage("Debe indicar un usuario responsable o el nombre de la persona asignada.");
        RuleFor(x => x.AssigneeName).MaximumLength(150);
        RuleFor(x => x.Department).MaximumLength(120);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class CreateWarrantyRequestValidator : AbstractValidator<CreateWarrantyRequest>
{
    public CreateWarrantyRequestValidator()
    {
        RuleFor(x => x.Provider).NotEmpty().MaximumLength(150);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("La fecha de fin de garantía debe ser mayor o igual a la fecha de inicio.");
        RuleFor(x => x.Terms).MaximumLength(1500);
    }
}

public sealed class UpdateWarrantyRequestValidator : AbstractValidator<UpdateWarrantyRequest>
{
    public UpdateWarrantyRequestValidator()
    {
        RuleFor(x => x.Provider).NotEmpty().MaximumLength(150);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate);
        RuleFor(x => x.Terms).MaximumLength(1500);
    }
}

public sealed class CreateMaintenancePlanRequestValidator : AbstractValidator<CreateMaintenancePlanRequest>
{
    public CreateMaintenancePlanRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1500);
        RuleFor(x => x.IntervalDays).GreaterThan(0).LessThanOrEqualTo(3650);
    }
}

public sealed class UpdateMaintenancePlanRequestValidator : AbstractValidator<UpdateMaintenancePlanRequest>
{
    public UpdateMaintenancePlanRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1500);
        RuleFor(x => x.IntervalDays).GreaterThan(0).LessThanOrEqualTo(3650);
    }
}

public sealed class CreateMaintenanceRecordRequestValidator : AbstractValidator<CreateMaintenanceRecordRequest>
{
    public CreateMaintenanceRecordRequestValidator()
    {
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Cost).GreaterThanOrEqualTo(0).When(x => x.Cost.HasValue);
        RuleFor(x => x.PartsUsed).MaximumLength(1000);
    }
}
