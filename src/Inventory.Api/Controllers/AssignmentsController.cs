using Inventory.Application.DTOs;
using Inventory.Application.Services;
using Inventory.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize]
public sealed class AssignmentsController(AssignmentService assignmentService) : ControllerBase
{
    [HttpPost("assets/{id:guid}/assign")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<AssignmentDto>> Assign(Guid id, [FromBody] AssignAssetRequest request, CancellationToken ct) =>
        Ok(await assignmentService.AssignAsync(id, request, ct));

    [HttpPost("assets/{id:guid}/return")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<AssignmentDto>> Return(Guid id, [FromBody] ReturnAssetRequest request, CancellationToken ct) =>
        Ok(await assignmentService.ReturnAsync(id, request, ct));

    [HttpGet("assets/{id:guid}/assignments")]
    public async Task<ActionResult<IReadOnlyList<AssignmentDto>>> History(Guid id, CancellationToken ct) =>
        Ok(await assignmentService.GetHistoryAsync(id, ct));

    [HttpGet("assignments/mine")]
    public async Task<ActionResult<IReadOnlyList<AssignmentDto>>> Mine([FromQuery] bool activeOnly = true, CancellationToken ct = default) =>
        Ok(await assignmentService.GetMyAssignmentsAsync(activeOnly, ct));
}
