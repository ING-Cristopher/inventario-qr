using Inventory.Application.Abstractions;
using Inventory.Application.DTOs;
using Inventory.Domain.Exceptions;

namespace Inventory.Application.Services;

public sealed class FileValidator : IFileValidator
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".pdf"
    };

    private static readonly Dictionary<string, string[]> ExtensionToMimeMap = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = ["image/jpeg", "image/jpg"],
        [".jpeg"] = ["image/jpeg", "image/jpg"],
        [".png"] = ["image/png"],
        [".webp"] = ["image/webp"],
        [".pdf"] = ["application/pdf"]
    };

    public async Task<ValidatedFileResult> ValidateAsync(
        Stream content,
        string fileName,
        string declaredContentType,
        long length,
        CancellationToken ct = default)
    {
        if (length <= 0)
        {
            throw CreateValidationError("file", "El archivo está vacío.");
        }

        if (length > MaxFileSizeBytes)
        {
            throw CreateValidationError("file", "El archivo excede el tamaño máximo permitido de 10 MB.");
        }

        var safeOriginalName = Path.GetFileName(fileName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(safeOriginalName))
        {
            throw CreateValidationError("file", "El nombre del archivo es inválido.");
        }

        var extension = Path.GetExtension(safeOriginalName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            throw CreateValidationError(
                "file",
                $"Extensión '{extension}' no permitida. Solo se admiten: .jpg, .jpeg, .png, .webp, .pdf.");
        }

        var normalizedMime = (declaredContentType ?? string.Empty).Trim().ToLowerInvariant();
        if (!ExtensionToMimeMap.TryGetValue(extension, out var allowedMimes) ||
            !allowedMimes.Contains(normalizedMime))
        {
            throw CreateValidationError(
                "file",
                $"Tipo MIME '{declaredContentType}' no corresponde a la extensión '{extension}'.");
        }

        var header = new byte[12];
        var totalRead = 0;
        while (totalRead < header.Length)
        {
            var read = await content.ReadAsync(header.AsMemory(totalRead, header.Length - totalRead), ct);
            if (read == 0) break;
            totalRead += read;
        }

        if (content.CanSeek)
        {
            content.Position = 0;
        }

        if (!MatchesMagicBytes(extension, header, totalRead))
        {
            throw CreateValidationError(
                "file",
                "La firma binaria (magic bytes) del archivo no coincide con el formato declarado.");
        }

        var canonicalMime = extension is ".jpg" or ".jpeg" ? "image/jpeg" : allowedMimes[0];
        return new ValidatedFileResult(extension, canonicalMime, safeOriginalName);
    }

    private static bool MatchesMagicBytes(string extension, byte[] header, int length) => extension switch
    {
        ".jpg" or ".jpeg" => length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
        ".png" => length >= 8 &&
                  header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                  header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
        ".webp" => length >= 12 &&
                   header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                   header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
        ".pdf" => length >= 5 &&
                  header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46 &&
                  header[4] == 0x2D,
        _ => false
    };

    private static ValidationAppException CreateValidationError(string field, string message) =>
        new("Error de validación de archivo.", new Dictionary<string, string[]> { [field] = [message] });
}
