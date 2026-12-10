using System.Text;
using Inventory.Application.DTOs;
using Inventory.Application.Services;
using Inventory.Domain.Enums;
using Inventory.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Inventory.Api.Controllers;

[ApiController]
[Route("api/v1/assets")]
[Authorize]
public sealed class AssetsController(AssetService assetService) : ControllerBase
{
    [HttpGet("public/{publicCode}")]
    [AllowAnonymous]
    [EnableRateLimiting("public-qr")]
    public async Task<ActionResult<PublicAssetDto>> GetPublicByCode(string publicCode, CancellationToken ct) =>
        Ok(await assetService.GetPublicByCodeAsync(publicCode, ct));

    [HttpGet]
    public async Task<ActionResult<PagedResult<AssetListItemDto>>> List(
        [FromQuery] string? q,
        [FromQuery] AssetStatus? status,
        [FromQuery] Guid? categoryId,
        [FromQuery] Guid? locationId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var filter = new AssetQueryFilter(q, status, categoryId, locationId, page, pageSize);
        return Ok(await assetService.ListAsync(filter, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AssetDetailDto>> GetById(Guid id, CancellationToken ct) =>
        Ok(await assetService.GetByIdAsync(id, ct));

    [HttpGet("by-code/{publicCode}")]
    public async Task<ActionResult<AssetDetailDto>> GetByPublicCode(string publicCode, CancellationToken ct) =>
        Ok(await assetService.GetByPublicCodeAsync(publicCode, ct));

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<AssetDetailDto>> Create([FromBody] CreateAssetRequest request, CancellationToken ct)
    {
        var created = await assetService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<AssetDetailDto>> Update(Guid id, [FromBody] UpdateAssetRequest request, CancellationToken ct) =>
        Ok(await assetService.UpdateAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await assetService.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/qr")]
    public async Task<IActionResult> GetQr(Guid id, [FromQuery] string format = "png", CancellationToken ct = default)
    {
        if (format.Equals("svg", StringComparison.OrdinalIgnoreCase))
        {
            var svg = await assetService.GenerateQrSvgAsync(id, ct);
            return File(Encoding.UTF8.GetBytes(svg), "image/svg+xml", $"asset-{id:N}.svg");
        }

        var png = await assetService.GenerateQrPngAsync(id, ct);
        return File(png, "image/png", $"asset-{id:N}.png");
    }

    [HttpPost("qr-batch")]
    public async Task<IActionResult> GenerateQrBatch([FromBody] QrBatchRequest request, CancellationToken ct)
    {
        var pdf = await assetService.GenerateQrBatchPdfAsync(request, ct);
        return File(pdf, "application/pdf", $"etiquetas-qr-{DateTime.UtcNow:yyyyMMddHHmm}.pdf");
    }

    [HttpPost("import")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<CsvImportResultDto>> ImportCsv(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Archivo requerido",
                Detail = "Debe adjuntar un archivo CSV válido."
            });
        }

        await using var stream = file.OpenReadStream();
        return Ok(await assetService.ImportCsvAsync(stream, ct));
    }

    [HttpGet("export")]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] string? q,
        [FromQuery] AssetStatus? status,
        [FromQuery] Guid? categoryId,
        [FromQuery] Guid? locationId,
        CancellationToken ct)
    {
        var csv = await assetService.ExportCsvAsync(new AssetQueryFilter(q, status, categoryId, locationId, 1, 10000), ct);
        return File(csv, "text/csv; charset=utf-8", $"inventario-{DateTime.UtcNow:yyyyMMdd}.csv");
    }
}
