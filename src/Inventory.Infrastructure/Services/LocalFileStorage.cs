using Inventory.Application.Abstractions;
using Inventory.Domain.Exceptions;
using Inventory.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Inventory.Infrastructure.Services;

public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _rootPath;

    public LocalFileStorage(IOptions<StorageSettings> options)
    {
        var configured = string.IsNullOrWhiteSpace(options.Value.UploadsPath)
            ? Path.Combine(AppContext.BaseDirectory, "uploads")
            : options.Value.UploadsPath;
        _rootPath = Path.GetFullPath(configured);
        Directory.CreateDirectory(_rootPath);
    }

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken ct = default)
    {
        var cleanExt = extension.StartsWith('.') ? extension.ToLowerInvariant() : "." + extension.ToLowerInvariant();
        var storageKey = $"{Guid.NewGuid():N}{cleanExt}";
        var fullPath = ResolveSafePath(storageKey);

        if (content.CanSeek)
        {
            content.Position = 0;
        }

        await using var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await content.CopyToAsync(target, ct);
        return storageKey;
    }

    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storageKey);
        if (!File.Exists(fullPath))
        {
            throw new NotFoundException("El archivo físico solicitado no existe.");
        }

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storageKey, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storageKey);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    public string ResolveSafePath(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey) ||
            storageKey.Contains("..") ||
            storageKey.IndexOfAny(['/', '\\']) >= 0)
        {
            throw new ForbiddenException("Clave de almacenamiento inválida.");
        }

        var combined = Path.GetFullPath(Path.Combine(_rootPath, storageKey));
        var normalizedRoot = _rootPath.EndsWith(Path.DirectorySeparatorChar)
            ? _rootPath
            : _rootPath + Path.DirectorySeparatorChar;

        if (!combined.StartsWith(normalizedRoot, StringComparison.Ordinal))
        {
            throw new ForbiddenException("Acceso de archivo fuera del directorio autorizado.");
        }

        return combined;
    }
}
