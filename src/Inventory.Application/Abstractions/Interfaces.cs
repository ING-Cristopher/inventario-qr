using Inventory.Application.DTOs;
using Inventory.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Application.Abstractions;

public interface IApplicationDbContext
{
    DbSet<Location> Locations { get; }
    DbSet<AssetCategory> AssetCategories { get; }
    DbSet<Asset> Assets { get; }
    DbSet<Assignment> Assignments { get; }
    DbSet<Warranty> Warranties { get; }
    DbSet<MaintenancePlan> MaintenancePlans { get; }
    DbSet<MaintenanceRecord> MaintenanceRecords { get; }
    DbSet<Attachment> Attachments { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<RefreshToken> RefreshTokens { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IUserDirectory
{
    Task<UserSummaryDto?> FindByIdAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<UserSummaryDto>> GetUsersByRolesAsync(IReadOnlyCollection<string> roles, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, UserSummaryDto>> GetUsersMapAsync(IEnumerable<Guid> userIds, CancellationToken ct = default);
}

public interface IFileStorage
{
    Task<string> SaveAsync(Stream content, string extension, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct = default);
    Task DeleteAsync(string storageKey, CancellationToken ct = default);
}

public interface IFileValidator
{
    Task<ValidatedFileResult> ValidateAsync(
        Stream content,
        string fileName,
        string declaredContentType,
        long length,
        CancellationToken ct = default);
}

public interface IQrCodeService
{
    byte[] GeneratePng(string url);
    string GenerateSvg(string url);
    byte[] GenerateLabelsPdf(IReadOnlyList<QrLabelItemDto> items);
}

public interface IEmailSender
{
    Task SendAsync(
        string toEmail,
        string toName,
        string subject,
        string htmlBody,
        string textBody,
        CancellationToken ct = default);
}

public interface IPublicCodeGenerator
{
    string Generate(int length = 12);
}

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    string? IpAddress { get; }
    bool IsInRole(string role);
}

public interface IAuditService
{
    Task LogAsync(
        Guid? assetId,
        string action,
        string entityName,
        string entityId,
        object? changes,
        CancellationToken ct = default);
}

public interface IAlertEvaluationService
{
    Task<AlertEvaluationResultDto> EvaluateAndDispatchAsync(
        DateOnly? referenceDate = null,
        CancellationToken ct = default);
}

public interface IAppOptions
{
    string PublicBaseUrl { get; }
}
