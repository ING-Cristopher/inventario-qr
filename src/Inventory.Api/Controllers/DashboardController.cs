using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using Inventory.Application.Services;
using Inventory.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Inventory.Api.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize]
public sealed class DashboardController(
    DashboardService dashboardService,
    IAlertEvaluationService alertEvaluationService) : ControllerBase
{
    [HttpGet("dashboard/summary")]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary([FromQuery] int days = 30, CancellationToken ct = default) =>
        Ok(await dashboardService.GetSummaryAsync(days, ct));

    [HttpGet("dashboard/upcoming")]
    public async Task<ActionResult<IReadOnlyList<UpcomingItemDto>>> GetUpcoming([FromQuery] int days = 30, CancellationToken ct = default) =>
        Ok(await dashboardService.GetUpcomingAsync(days, ct));

    [HttpGet("notifications")]
    public async Task<ActionResult<PagedResult<NotificationDto>>> GetNotifications(
        [FromQuery] bool unreadOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await dashboardService.GetNotificationsAsync(unreadOnly, page, pageSize, ct));

    [HttpPost("notifications/{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await dashboardService.MarkNotificationReadAsync(id, ct);
        return NoContent();
    }

    [HttpPost("notifications/evaluate")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<AlertEvaluationResultDto>> EvaluateNow([FromQuery] DateOnly? referenceDate = null, CancellationToken ct = default) =>
        Ok(await alertEvaluationService.EvaluateAndDispatchAsync(referenceDate, ct));

    [HttpGet("audit-logs")]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Encargado}")]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAuditLogs(
        [FromQuery] Guid? assetId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30,
        CancellationToken ct = default) =>
        Ok(await dashboardService.GetAuditLogsAsync(assetId, page, pageSize, ct));
}
