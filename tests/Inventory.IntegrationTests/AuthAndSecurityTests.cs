using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Inventory.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Inventory.IntegrationTests;

[Collection("Integration")]
public sealed class AuthAndSecurityTests(InventoryApiFixture fixture)
{
    [Fact]
    public async Task Login_IssuesJwtAndHttpOnlyRefreshCookie_AndSecurityHeaders()
    {
        var client = fixture.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "admin@empresa.local",
            password = "Admin123!"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("X-Content-Type-Options", out var nosniff));
        Assert.Contains("nosniff", nosniff);
        Assert.True(response.Headers.TryGetValues("X-Frame-Options", out var xfo));
        Assert.Contains("DENY", xfo);

        var setCookie = response.Headers.GetValues("Set-Cookie").FirstOrDefault(c => c.StartsWith("inv_refresh="));
        Assert.NotNull(setCookie);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);

        var body = await response.Content.ReadFromJsonAsync<AuthPayload>();
        Assert.NotNull(body);
        Assert.False(string.IsNullOrWhiteSpace(body.AccessToken));
        Assert.Contains("Admin", body.User.Roles);
    }

    [Fact]
    public async Task RefreshToken_RotatesAndDetectsReuse_RevokingActiveFamily()
    {
        var client = fixture.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var login = await fixture.LoginAsync(client, "tecnico@empresa.local", "Tecnico123!");

        // 1. Primera rotación válida usando el refresh token original
        var refresh1Resp = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refresh1Resp.StatusCode);
        var rotated = await refresh1Resp.Content.ReadFromJsonAsync<AuthPayload>();
        Assert.NotNull(rotated);
        Assert.NotEqual(login.RefreshToken, rotated.RefreshToken);

        // 2. Reuso malicioso del refresh token ya rotado -> 401 y revocación en cascada
        var reuseResp = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResp.StatusCode);

        // 3. El token recién emitido también debe quedar revocado tras detectar reuso
        var victimResp = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = rotated.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, victimResp.StatusCode);

        // Verificar registro en audit_logs
        using var adminClient = await fixture.CreateAuthenticatedClientAsync("admin@empresa.local", "Admin123!");
        var logsJson = await adminClient.GetStringAsync("/api/v1/audit-logs?pageSize=20");
        Assert.Contains("RefreshTokenReuseDetected", logsJson);
    }

    [Fact]
    public async Task Logout_RevokesRefreshToken()
    {
        var client = fixture.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var login = await fixture.LoginAsync(client, "consulta@empresa.local", "Consulta123!");

        var logoutResp = await client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken = login.RefreshToken });
        Assert.Equal(HttpStatusCode.NoContent, logoutResp.StatusCode);

        var refreshResp = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, refreshResp.StatusCode);
    }

    [Fact]
    public async Task AccountLockout_TriggersAfterFiveFailedAttempts()
    {
        using var adminClient = await fixture.CreateAuthenticatedClientAsync("admin@empresa.local", "Admin123!");
        var email = $"lockout.{Guid.NewGuid():N}@empresa.local";

        var createResp = await adminClient.PostAsJsonAsync("/api/v1/auth/users", new
        {
            email,
            password = "UserPass123!",
            fullName = "Usuario Lockout",
            department = "Pruebas",
            roles = new[] { "Consulta" }
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var anonClient = fixture.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            var bad = await anonClient.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "WrongPassword1!" });
            Assert.True(bad.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Locked);
        }

        // Incluso con la contraseña correcta debe devolver 423 Locked
        var lockedResp = await anonClient.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "UserPass123!" });
        Assert.Equal(HttpStatusCode.Locked, lockedResp.StatusCode);
    }

    [Fact]
    public async Task RbacMatrix_AndAnonymousPublicEndpoint_AreStrictlyEnforced()
    {
        using var anon = fixture.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var consulta = await fixture.CreateAuthenticatedClientAsync("consulta@empresa.local", "Consulta123!");
        using var tecnico = await fixture.CreateAuthenticatedClientAsync("tecnico@empresa.local", "Tecnico123!");
        using var encargado = await fixture.CreateAuthenticatedClientAsync("encargado@empresa.local", "Encargado123!");
        using var admin = await fixture.CreateAuthenticatedClientAsync("admin@empresa.local", "Admin123!");

        // Obtener un activo existente para pruebas
        var listResp = await consulta.GetFromJsonAsync<JsonElement>("/api/v1/assets?pageSize=1");
        var firstItem = listResp.GetProperty("items")[0];
        var assetId = firstItem.GetProperty("id").GetGuid();
        var publicCode = firstItem.GetProperty("publicCode").GetString()!;

        // 1. Anónimo: bloqueado en endpoints privados, permitido en /public/{code} sin exponer datos sensibles
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/v1/assets")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync($"/api/v1/assets/by-code/{publicCode}")).StatusCode);

        var pubResp = await anon.GetAsync($"/api/v1/assets/public/{publicCode}");
        Assert.Equal(HttpStatusCode.OK, pubResp.StatusCode);
        var pubJson = await pubResp.Content.ReadAsStringAsync();
        Assert.Contains(publicCode, pubJson);
        Assert.DoesNotContain("serialNumber", pubJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("purchaseCost", pubJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("currentAssignment", pubJson, StringComparison.OrdinalIgnoreCase);

        // 2. Consulta: solo lectura
        Assert.Equal(HttpStatusCode.Forbidden, (await consulta.PostAsJsonAsync("/api/v1/assets", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await consulta.PostAsJsonAsync($"/api/v1/assets/{assetId}/maintenance", new { type = "Corrective", description = "No permitido" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await consulta.GetAsync("/api/v1/auth/users")).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await consulta.GetAsync("/hangfire")).StatusCode);

        // 3. Técnico: puede registrar mantenimiento, no crear activos ni asignar ni administrar usuarios
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.PostAsJsonAsync("/api/v1/assets", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.PostAsJsonAsync($"/api/v1/assets/{assetId}/assign", new { assigneeName = "Alguien" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await tecnico.GetAsync("/api/v1/auth/users")).StatusCode);

        var maintResp = await tecnico.PostAsJsonAsync($"/api/v1/assets/{assetId}/maintenance", new
        {
            type = "Corrective",
            description = "Inspección de rutina por técnico"
        });
        Assert.Equal(HttpStatusCode.Created, maintResp.StatusCode);

        // 4. Encargado: no accede a /auth/users ni /notifications/evaluate ni /hangfire
        Assert.Equal(HttpStatusCode.Forbidden, (await encargado.GetAsync("/api/v1/auth/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await encargado.PostAsync("/api/v1/notifications/evaluate", null)).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await encargado.GetAsync("/hangfire")).StatusCode);

        // 5. Admin: acceso completo incluyendo usuarios y Hangfire
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/v1/auth/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/hangfire")).StatusCode);
    }

    [Fact]
    public async Task Attachments_RejectDangerousFiles_AllowValidPng_AndProtectDownloads()
    {
        using var anon = fixture.CreateClient();
        using var tecnico = await fixture.CreateAuthenticatedClientAsync("tecnico@empresa.local", "Tecnico123!");
        using var admin = await fixture.CreateAuthenticatedClientAsync("admin@empresa.local", "Admin123!");

        var listResp = await tecnico.GetFromJsonAsync<JsonElement>("/api/v1/assets?pageSize=1");
        var assetId = listResp.GetProperty("items")[0].GetProperty("id").GetGuid();

        // 1. Archivo HTML disfrazado de PNG -> 400
        using var spoofedForm = new MultipartFormDataContent();
        var spoofedContent = new ByteArrayContent(Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>"));
        spoofedContent.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
        spoofedForm.Add(spoofedContent, "file", "evil.png");
        var badUpload = await tecnico.PostAsync($"/api/v1/assets/{assetId}/attachments", spoofedForm);
        Assert.Equal(HttpStatusCode.BadRequest, badUpload.StatusCode);

        // 2. PNG real -> 201
        var validPng = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
        using var validForm = new MultipartFormDataContent();
        var pngContent = new ByteArrayContent(validPng);
        pngContent.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
        validForm.Add(pngContent, "file", "evidencia.png");
        var okUpload = await tecnico.PostAsync($"/api/v1/assets/{assetId}/attachments", validForm);
        Assert.Equal(HttpStatusCode.Created, okUpload.StatusCode);

        var attJson = await okUpload.Content.ReadFromJsonAsync<JsonElement>();
        var attId = attJson.GetProperty("id").GetGuid();

        // 3. Descarga anónima bloqueada -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync($"/api/v1/attachments/{attId}")).StatusCode);

        // 4. Descarga autenticada con nosniff
        var dlResp = await tecnico.GetAsync($"/api/v1/attachments/{attId}");
        Assert.Equal(HttpStatusCode.OK, dlResp.StatusCode);
        Assert.Contains("nosniff", dlResp.Headers.GetValues("X-Content-Type-Options"));
        Assert.Equal(validPng, await dlResp.Content.ReadAsByteArrayAsync());

        // Limpieza
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/v1/attachments/{attId}")).StatusCode);
    }

    [Fact]
    public async Task LoginRateLimiting_Returns429_WhenExceeded()
    {
        using var limitedFactory = fixture.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:LoginPermitLimit", "3");
        });

        using var client = limitedFactory.CreateClient();
        for (var i = 0; i < 3; i++)
        {
            var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "nobody@empresa.local", password = "Bad1!" });
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }

        var throttled = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "nobody@empresa.local", password = "Bad1!" });
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
    }
}
