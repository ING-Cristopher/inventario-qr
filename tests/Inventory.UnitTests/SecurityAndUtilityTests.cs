using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Inventory.Application.DTOs;
using Inventory.Application.Services;
using Inventory.Domain.Exceptions;
using Inventory.Infrastructure.Identity;
using Inventory.Infrastructure.Options;
using Inventory.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace Inventory.UnitTests;

public sealed class SecurityAndUtilityTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"inv-unit-{Guid.NewGuid():N}");

    public SecurityAndUtilityTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void PublicCodeGenerator_GeneratesUniqueSafeCodes()
    {
        var generator = new PublicCodeGenerator();
        var codes = new HashSet<string>();

        for (var i = 0; i < 500; i++)
        {
            var code = generator.Generate(12);
            Assert.Equal(12, code.Length);
            Assert.DoesNotContain('0', code);
            Assert.DoesNotContain('O', code);
            Assert.DoesNotContain('I', code);
            Assert.DoesNotContain('1', code);
            Assert.True(codes.Add(code));
        }
    }

    [Fact]
    public async Task FileValidator_AcceptsValidMagicBytes_ForPngJpegWebpPdf()
    {
        var validator = new FileValidator();

        var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
        using var pngStream = new MemoryStream(pngBytes);
        var pngResult = await validator.ValidateAsync(pngStream, "foto.PNG", "image/png", pngBytes.Length);
        Assert.Equal(".png", pngResult.SafeExtension);
        Assert.Equal("image/png", pngResult.ContentType);

        var jpgBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46 };
        using var jpgStream = new MemoryStream(jpgBytes);
        var jpgResult = await validator.ValidateAsync(jpgStream, "equipo.jpg", "image/jpeg", jpgBytes.Length);
        Assert.Equal(".jpg", jpgResult.SafeExtension);

        var webpBytes = new byte[] { 0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50 };
        using var webpStream = new MemoryStream(webpBytes);
        var webpResult = await validator.ValidateAsync(webpStream, "equipo.webp", "image/webp", webpBytes.Length);
        Assert.Equal(".webp", webpResult.SafeExtension);

        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n");
        using var pdfStream = new MemoryStream(pdfBytes);
        var pdfResult = await validator.ValidateAsync(pdfStream, "factura.pdf", "application/pdf", pdfBytes.Length);
        Assert.Equal(".pdf", pdfResult.SafeExtension);
    }

    [Fact]
    public async Task FileValidator_RejectsDangerousSpoofedAndOversizedFiles()
    {
        var validator = new FileValidator();

        using var htmlStream = new MemoryStream(Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>"));
        await Assert.ThrowsAsync<ValidationAppException>(() =>
            validator.ValidateAsync(htmlStream, "malicious.html", "text/html", htmlStream.Length));

        using var svgStream = new MemoryStream(Encoding.UTF8.GetBytes("<svg onload=alert(1)></svg>"));
        await Assert.ThrowsAsync<ValidationAppException>(() =>
            validator.ValidateAsync(svgStream, "vector.svg", "image/svg+xml", svgStream.Length));

        // PNG falso (extensión y MIME dicen PNG pero los bytes son HTML/script)
        var spoofedBytes = Encoding.UTF8.GetBytes("<script>alert(1)</script>");
        using var spoofedStream = new MemoryStream(spoofedBytes);
        await Assert.ThrowsAsync<ValidationAppException>(() =>
            validator.ValidateAsync(spoofedStream, "fake.png", "image/png", spoofedBytes.Length));

        // Tamaño mayor a 10 MB
        var pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
        using var bigStream = new MemoryStream(pngHeader);
        await Assert.ThrowsAsync<ValidationAppException>(() =>
            validator.ValidateAsync(bigStream, "huge.png", "image/png", FileValidator.MaxFileSizeBytes + 1));

        // Archivo vacío
        using var emptyStream = new MemoryStream([]);
        await Assert.ThrowsAsync<ValidationAppException>(() =>
            validator.ValidateAsync(emptyStream, "empty.png", "image/png", 0));
    }

    [Fact]
    public async Task LocalFileStorage_SavesReadsDeletes_AndBlocksPathTraversal()
    {
        var storage = new LocalFileStorage(Microsoft.Extensions.Options.Options.Create(new StorageSettings
        {
            UploadsPath = _tempDir
        }));

        var payload = Encoding.UTF8.GetBytes("contenido-binario-prueba");
        using var ms = new MemoryStream(payload);
        var key = await storage.SaveAsync(ms, ".pdf");

        await using (var readStream = await storage.OpenReadAsync(key))
        using (var copy = new MemoryStream())
        {
            await readStream.CopyToAsync(copy);
            Assert.Equal(payload, copy.ToArray());
        }

        await storage.DeleteAsync(key);
        await Assert.ThrowsAsync<NotFoundException>(() => storage.OpenReadAsync(key));

        await Assert.ThrowsAsync<ForbiddenException>(() => storage.OpenReadAsync("../etc/passwd"));
        await Assert.ThrowsAsync<ForbiddenException>(() => storage.OpenReadAsync("sub/dir.png"));
        await Assert.ThrowsAsync<ForbiddenException>(() => storage.OpenReadAsync("..\\windows.txt"));
        await Assert.ThrowsAsync<ForbiddenException>(() => storage.OpenReadAsync(""));
    }

    [Fact]
    public void JwtTokenService_ValidatesKeyLength_AndIssuesTokens()
    {
        Assert.Throws<InvalidOperationException>(() => new JwtTokenService(
            Microsoft.Extensions.Options.Options.Create(new JwtSettings { SigningKey = "short-key" })));

        var service = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(new JwtSettings
        {
            SigningKey = "super-secure-signing-key-with-more-than-48-characters-123456",
            Issuer = "InventarioQR",
            Audience = "InventarioQR.Web",
            AccessTokenMinutes = 15
        }));

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = "tecnico@empresa.local",
            FullName = "Marco Rivas"
        };

        var (token, expiresAt) = service.CreateAccessToken(user, ["Tecnico"]);
        Assert.True(expiresAt > DateTimeOffset.UtcNow);

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal(user.Id.ToString(), parsed.Claims.First(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal("Tecnico", parsed.Claims.First(c => c.Type == ClaimTypes.Role).Value);

        var (rawRefresh, hash1) = service.CreateRefreshToken();
        var hash2 = service.HashToken(rawRefresh);
        Assert.NotEqual(rawRefresh, hash1);
        Assert.Equal(hash1, hash2);
        Assert.Equal(64, hash1.Length);
    }

    [Fact]
    public void QrCodeService_GeneratesValidPngSvgAndBatchPdf()
    {
        var svc = new QrCodeService();
        var png = svc.GeneratePng("http://localhost:8090/a/TEST1234");
        Assert.True(png.Length > 8 && png[0] == 0x89 && png[1] == 0x50);

        var svg = svc.GenerateSvg("http://localhost:8090/a/TEST1234");
        Assert.Contains("<svg", svg);

        var pdf = svc.GenerateLabelsPdf(
        [
            new QrLabelItemDto("Compresor", "EQ-0001", "TEST12345678", "Taller A", "http://localhost:8090/a/TEST12345678")
        ]);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));
    }
}
