namespace TheatreERP.Application.Common.Models;

/// <summary>
/// Generic API response envelope.
/// Every controller action wraps its payload in this type so that
/// callers always receive a consistent response shape.
/// </summary>
/// <typeparam name="T">The payload data type.</typeparam>
public sealed class ApiResponse<T>
{
    public bool Succeeded { get; init; }
    public T? Data { get; init; }
    public string? Message { get; init; }
    public IEnumerable<string> Errors { get; init; } = Enumerable.Empty<string>();

    private ApiResponse() { }

    /// <summary>Creates a successful response carrying <paramref name="data"/>.</summary>
    public static ApiResponse<T> Success(T data, string? message = null) => new()
    {
        Succeeded = true,
        Data = data,
        Message = message ?? "Operation completed successfully."
    };

    /// <summary>Creates a failure response with optional detail errors.</summary>
    public static ApiResponse<T> Failure(string message, IEnumerable<string>? errors = null) => new()
    {
        Succeeded = false,
        Message = message,
        Errors = errors ?? Enumerable.Empty<string>()
    };
}

/// <summary>
/// Non-generic API response for commands that return no payload.
/// </summary>
public sealed class ApiResponse
{
    public bool Succeeded { get; init; }
    public string? Message { get; init; }
    public IEnumerable<string> Errors { get; init; } = Enumerable.Empty<string>();

    public static ApiResponse Success(string? message = null) => new()
    {
        Succeeded = true,
        Message = message ?? "Operation completed successfully."
    };

    public static ApiResponse Failure(string message, IEnumerable<string>? errors = null) => new()
    {
        Succeeded = false,
        Message = message,
        Errors = errors ?? Enumerable.Empty<string>()
    };
}

/// <summary>
/// Paginated list wrapper returned by list queries.
/// </summary>
/// <typeparam name="T">The item type.</typeparam>
public sealed class PagedResponse<T>
{
    public IReadOnlyList<T> Items { get; init; } = new List<T>();
    public int TotalCount { get; init; }
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasPreviousPage => PageNumber > 1;
    public bool HasNextPage => PageNumber < TotalPages;
}
