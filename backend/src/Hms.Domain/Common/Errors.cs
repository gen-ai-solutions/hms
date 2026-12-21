namespace Hms.Domain.Common;

/// <summary>
/// Base for every expected failure that should reach the caller as a clear message
/// (bad input, missing record, rule broken). Unexpected failures stay ordinary exceptions
/// and become a generic 500 with no details.
/// </summary>
/// <param name="code">Stable machine-readable code, for example <c>slot_taken</c>. Screens may switch on it.</param>
/// <param name="message">Human-readable explanation, safe to show to the user.</param>
public abstract class AppException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>Input is invalid. Maps to 400 with an <c>errors</c> object keyed by field.</summary>
public sealed class ValidationException : AppException
{
    public ValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("validation_failed", "One or more fields are invalid.")
    {
        Errors = errors;
    }

    public ValidationException(string field, string error)
        : this(new Dictionary<string, string[]> { [field] = [error] })
    {
    }

    /// <summary>Field errors with a more specific code, for a check the screen should explain (for example a medicine allergy).</summary>
    public ValidationException(string code, string message, IReadOnlyDictionary<string, string[]> errors)
        : base(code, message)
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}

/// <summary>The record does not exist, or the caller may not know it exists. Maps to 404.</summary>
public sealed class NotFoundException(string what)
    : AppException("not_found", $"{what} was not found.");

/// <summary>The change clashes with current data (duplicate, slot taken). Maps to 409.</summary>
public sealed class ConflictException(string code, string message) : AppException(code, message);

/// <summary>Credentials were not accepted. Maps to 401.</summary>
public sealed class UnauthorizedException(string code, string message) : AppException(code, message);

/// <summary>The caller is known but not allowed to do this. Maps to 403.</summary>
public sealed class ForbiddenException(string code, string message) : AppException(code, message)
{
    public ForbiddenException(string message)
        : this("forbidden", message)
    {
    }
}

/// <summary>The request is well formed but a business rule refuses it (for example a
/// status change that skips a step). Maps to 422.</summary>
public sealed class BusinessRuleException(string code, string message) : AppException(code, message);
