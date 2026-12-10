using System.Security.Cryptography;
using Inventory.Application.Abstractions;

namespace Inventory.Infrastructure.Services;

public sealed class PublicCodeGenerator : IPublicCodeGenerator
{
    private const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    public string Generate(int length = 12)
    {
        if (length < 8 || length > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "La longitud del código público debe estar entre 8 y 20 caracteres.");
        }

        return RandomNumberGenerator.GetString(Alphabet, length);
    }
}
