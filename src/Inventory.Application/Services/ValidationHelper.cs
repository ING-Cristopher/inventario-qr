using FluentValidation;
using Inventory.Domain.Exceptions;

namespace Inventory.Application.Services;

internal static class ValidationHelper
{
    public static async Task ValidateOrThrowAsync<T>(
        IValidator<T> validator,
        T instance,
        CancellationToken ct)
    {
        var result = await validator.ValidateAsync(instance, ct);
        if (!result.IsValid)
        {
            var errors = result.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => string.IsNullOrWhiteSpace(g.Key) ? "request" : g.Key,
                    g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

            throw new ValidationAppException("Uno o más errores de validación ocurrieron.", errors);
        }
    }
}
