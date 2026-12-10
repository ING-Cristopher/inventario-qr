using Inventory.Application.DTOs;
using Inventory.Application.Services;
using Inventory.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize]
public sealed class CatalogsController(CatalogService catalogService) : ControllerBase
{
    [HttpGet("locations")]
    public async Task<ActionResult<IReadOnlyList<LocationDto>>> ListLocations(CancellationToken ct) =>
        Ok(await catalogService.ListLocationsAsync(ct));

    [HttpPost("locations")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<LocationDto>> CreateLocation([FromBody] CreateLocationRequest request, CancellationToken ct)
    {
        var created = await catalogService.CreateLocationAsync(request, ct);
        return Created($"/api/v1/locations/{created.Id}", created);
    }

    [HttpPut("locations/{id:guid}")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<LocationDto>> UpdateLocation(Guid id, [FromBody] UpdateLocationRequest request, CancellationToken ct) =>
        Ok(await catalogService.UpdateLocationAsync(id, request, ct));

    [HttpDelete("locations/{id:guid}")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<IActionResult> DeleteLocation(Guid id, CancellationToken ct)
    {
        await catalogService.DeleteLocationAsync(id, ct);
        return NoContent();
    }

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<AssetCategoryDto>>> ListCategories(CancellationToken ct) =>
        Ok(await catalogService.ListCategoriesAsync(ct));

    [HttpPost("categories")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<AssetCategoryDto>> CreateCategory([FromBody] CreateAssetCategoryRequest request, CancellationToken ct)
    {
        var created = await catalogService.CreateCategoryAsync(request, ct);
        return Created($"/api/v1/categories/{created.Id}", created);
    }

    [HttpPut("categories/{id:guid}")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<AssetCategoryDto>> UpdateCategory(Guid id, [FromBody] UpdateAssetCategoryRequest request, CancellationToken ct) =>
        Ok(await catalogService.UpdateCategoryAsync(id, request, ct));

    [HttpDelete("categories/{id:guid}")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken ct)
    {
        await catalogService.DeleteCategoryAsync(id, ct);
        return NoContent();
    }
}
