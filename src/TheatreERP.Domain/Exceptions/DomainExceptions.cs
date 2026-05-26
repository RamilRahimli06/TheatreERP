namespace TheatreERP.Domain.Exceptions;

/// <summary>
/// Thrown when a requested resource cannot be found.
/// Maps to HTTP 404 Not Found at the API boundary.
/// </summary>
public sealed class NotFoundException : Exception
{
    public NotFoundException(string entityName, object key)
        : base($"Entity '{entityName}' with key '{key}' was not found.") { }

    public NotFoundException(string message) : base(message) { }
}

/// <summary>
/// Thrown when a business rule is violated.
/// Maps to HTTP 422 Unprocessable Entity at the API boundary.
/// </summary>
public sealed class BusinessRuleException : Exception
{
    public BusinessRuleException(string message) : base(message) { }
}

/// <summary>
/// Thrown when the caller does not have sufficient privileges.
/// Maps to HTTP 403 Forbidden at the API boundary.
/// </summary>
public sealed class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException()
        : base("You do not have permission to perform this action.") { }

    public ForbiddenAccessException(string message) : base(message) { }
}

/// <summary>
/// Thrown when one or more input validation rules fail.
/// Maps to HTTP 400 Bad Request at the API boundary.
/// Carries a property-keyed error dictionary.
/// </summary>
public sealed class ValidationException : Exception
{
    public IDictionary<string, string[]> Errors { get; }

    public ValidationException(IDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.")
    {
        Errors = errors;
    }
}

/// <summary>
/// Thrown when a new rehearsal would overlap an existing booking for the same room.
/// Maps to HTTP 409 Conflict at the API boundary.
/// </summary>
public sealed class ScheduleConflictException : Exception
{
    public ScheduleConflictException(string roomName, DateTime start, DateTime end)
        : base($"Room '{roomName}' is already booked between "
             + $"{start:dd/MM/yyyy HH:mm} and {end:HH:mm}.") { }
}
