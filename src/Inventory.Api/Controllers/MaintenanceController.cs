using Inventory.Application.DTOs;
using Inventory.Application.Services;
using Inventory.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize]
public sealed class MaintenanceController(MaintenanceService maintenanceService) : ControllerBase
{
    [HttpPost("assets/{id:guid}/warranties")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<WarrantyDto>> CreateWarranty(Guid id, [FromBody] CreateWarrantyRequest request, CancellationToken ct)
    {
        var created = await maintenanceService.CreateWarrantyAsync(id, request, ct);
        return Created($"/api/v1/warranties/{created.Id}", created);
    }

    [HttpPut("warranties/{warrantyId:guid}")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<WarrantyDto>> UpdateWarranty(Guid warrantyId, [FromBody] UpdateWarrantyRequest request, CancellationToken ct) =>
        Ok(await maintenanceService.UpdateWarrantyAsync(warrantyId, request, ct));

    [HttpDelete("warranties/{warrantyId:guid}")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<IActionResult> DeleteWarranty(Guid warrantyId, CancellationToken ct)
    {
        await maintenanceService.DeleteWarrantyAsync(warrantyId, ct);
        return NoContent();
    }

    [HttpPost("assets/{id:guid}/maintenance-plans")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<MaintenancePlanDto>> CreatePlan(Guid id, [FromBody] CreateMaintenancePlanRequest request, CancellationToken ct)
    {
        var created = await maintenanceService.CreatePlanAsync(id, request, ct);
        return Created($"/api/v1/maintenance-plans/{created.Id}", created);
    }

    [HttpPut("maintenance-plans/{planId:guid}")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<MaintenancePlanDto>> UpdatePlan(Guid planId, [FromBody] UpdateMaintenancePlanRequest request, CancellationToken ct) =>
        Ok(await maintenanceService.UpdatePlanAsync(planId, request, ct));

    [HttpDelete("maintenance-plans/{planId:guid}")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<IActionResult> DeletePlan(Guid planId, CancellationToken ct)
    {
        await maintenanceService.DeletePlanAsync(planId, ct);
        return NoContent();
    }

    [HttpGet("assets/{id:guid}/maintenance")]
    public async Task<ActionResult<IReadOnlyList<MaintenanceRecordDto>>> ListRecords(Guid id, CancellationToken ct) =>
        Ok(await maintenanceService.ListRecordsAsync(id, ct));

    [HttpPost("assets/{id:guid}/maintenance")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado},{RoleNames.Tecnico}")]
    public async Task<ActionResult<MaintenanceRecordDto>> RegisterRecord(Guid id, [FromBody] CreateMaintenanceRecordRequest request, CancellationToken ct)
    {
        var created = await maintenanceService.RegisterRecordAsync(id, request, ct);
        return Created($"/api/v1/assets/{id}/maintenance/{created.Id}", created);
    }
}
