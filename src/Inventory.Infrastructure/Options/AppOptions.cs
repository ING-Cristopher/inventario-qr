using Inventory.Application.Abstractions;

namespace Inventory.Infrastructure.Options;

public sealed class AppSettings : IAppOptions
{
    public const string SectionName = "App";
    public string PublicBaseUrl { get; set; } = "http://localhost:8090";
}

public sealed class JwtSettings
{
    public const string SectionName = "Jwt";
    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "InventarioQR";
    public string Audience { get; set; } = "InventarioQR.Web";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}

public sealed class StorageSettings
{
    public const string SectionName = "Storage";
    public string UploadsPath { get; set; } = "/app/uploads";
}

public sealed class SmtpSettings
{
    public const string SectionName = "Smtp";
    public string Host { get; set; } = "mailpit";
    public int Port { get; set; } = 1025;
    public bool UseSsl { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "alertas@empresa.local";
    public string FromName { get; set; } = "InventarioQR Alertas";
}

public sealed class DatabaseSettings
{
    public const string SectionName = "Database";
    public bool AutoMigrate { get; set; }
    public bool SeedDefaultUsers { get; set; }
    public bool SeedSampleData { get; set; }
}
