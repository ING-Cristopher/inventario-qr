using Inventory.Application.DTOs;
using Inventory.Application.Services;
using Inventory.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize]
public sealed class AttachmentsController(AttachmentService attachmentService) : ControllerBase
{
    [HttpPost("assets/{id:guid}/attachments")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado},{RoleNames.Tecnico}")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<AttachmentDto>> Upload(
        Guid id,
        [FromForm] Guid? maintenanceRecordId,
        IFormFile file,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Archivo requerido",
                Detail = "Debe enviar un archivo."
            });
        }

        await using var stream = file.OpenReadStream();
        var created = await attachmentService.UploadAsync(
            id,
            maintenanceRecordId,
            stream,
            file.FileName,
            file.ContentType,
            file.Length,
            ct);

        return Created($"/api/v1/attachments/{created.Id}", created);
    }

    [HttpGet("attachments/{id:guid}")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var (meta, stream) = await attachmentService.OpenDownloadAsync(id, ct);
        Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
        return File(stream, meta.ContentType, meta.FileName);
    }

    [HttpDelete("attachments/{id:guid}")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await attachmentService.DeleteAsync(id, ct);
        return NoContent();
    }
}
