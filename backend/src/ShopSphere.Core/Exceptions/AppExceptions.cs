namespace ShopSphere.Core.Exceptions;

/// <summary>Base type for expected, client-facing errors that map to 4xx responses.</summary>
public abstract class AppException(string message) : Exception(message);

public sealed class NotFoundException(string message) : AppException(message)
{
    public static NotFoundException For(string entity, object key) => new($"{entity} '{key}' was not found.");
}

public sealed class BusinessRuleException(string message) : AppException(message);

public sealed class ConflictException(string message) : AppException(message);

public sealed class ForbiddenException(string message) : AppException(message);

public sealed class UnauthorizedException(string message) : AppException(message);

/// <summary>Raised by the data layer when an optimistic concurrency check fails.</summary>
public sealed class ConcurrencyException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The client's precondition (If-Match) no longer matches the current state of the resource.</summary>
public sealed class PreconditionFailedException(string message) : AppException(message);

/// <summary>An Idempotency-Key was reused with a different request payload.</summary>
public sealed class IdempotencyKeyReusedException(string message) : AppException(message);

/// <summary>Raised by the data layer when a unique index rejects an insert.</summary>
public sealed class DuplicateKeyException(string message, Exception? inner = null) : Exception(message, inner);
