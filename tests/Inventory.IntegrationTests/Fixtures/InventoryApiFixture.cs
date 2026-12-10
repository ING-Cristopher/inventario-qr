using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Inventory.Application.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace Inventory.IntegrationTests.Fixtures;

public sealed record SentEmail(string ToEmail, string ToName, string Subject, string HtmlBody, string TextBody);

public sealed class FakeEmailSender : IEmailSender
{
    public ConcurrentBag<SentEmail> Sent { get; } = [];

    public Task SendAsync(
        string toEmail,
        string toName,
        string subject,
        string htmlBody,
        string textBody,
        CancellationToken ct = default)
    {
        Sent.Add(new SentEmail(toEmail, toName, subject, htmlBody, textBody));
        return Task.CompletedTask;
    }

    public void Clear() => Sent.Clear();
}

[CollectionDefinition("Integration")]
public sealed class IntegrationCollection : ICollectionFixture<InventoryApiFixture>;

public sealed class InventoryApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("inventario_test")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    private readonly string _uploadsDir = Path.Combine(Path.GetTempPath(), $"inv-int-{Guid.NewGuid():N}");

    public FakeEmailSender EmailSender { get; } = new();

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_uploadsDir);
        await _postgres.StartAsync();
        // Fuerza el arranque del host, migraciones y seed una sola vez
        _ = Server;
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        if (Directory.Exists(_uploadsDir))
        {
            Directory.Delete(_uploadsDir, recursive: true);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _postgres.GetConnectionString());
        builder.UseSetting("Storage:UploadsPath", _uploadsDir);
        builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-with-at-least-48-chars-12345");
        builder.UseSetting("Jwt:Issuer", "InventarioQR");
        builder.UseSetting("Jwt:Audience", "InventarioQR.Web");
        builder.UseSetting("App:PublicBaseUrl", "http://localhost:8090");
        builder.UseSetting("Database:AutoMigrate", "true");
        builder.UseSetting("Database:SeedDefaultUsers", "true");
        builder.UseSetting("Database:SeedSampleData", "true");
        builder.UseSetting("Hangfire:Enabled", "true");
        builder.UseSetting("RateLimiting:LoginPermitLimit", "200");
        builder.UseSetting("RateLimiting:PublicQrPermitLimit", "200");
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:8090");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(EmailSender);
        });
    }

    public async Task<AuthPayload> LoginAsync(HttpClient client, string email, string password)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        resp.EnsureSuccessStatusCode();
        var payload = await resp.Content.ReadFromJsonAsync<AuthPayload>();
        return payload!;
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string password)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var auth = await LoginAsync(client, email, password);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }
}

public sealed record AuthPayload(string AccessToken, DateTimeOffset ExpiresAt, UserInfoPayload User, string RefreshToken);
public sealed record UserInfoPayload(Guid Id, string Email, string FullName, string? Department, bool IsActive, List<string> Roles);
