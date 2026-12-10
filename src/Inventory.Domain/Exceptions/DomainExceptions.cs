namespace Inventory.Domain.Exceptions;

public class DomainException(string message) : Exception(message);

public class NotFoundException(string message) : Exception(message);

public class ConflictException(string message) : Exception(message);

public class ForbiddenException(string message) : Exception(message);

public class ValidationAppException(string message, IReadOnlyDictionary<string, string[]> errors)
    : Exception(message)
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}
