using System.Net;
using System.Text.Json;
using TheatreERP.Domain.Exceptions;

namespace TheatreERP.WebAPI.Middleware;

/// <summary>
/// Central exception handler middleware.
/// Catches every unhandled exception from the pipeline, maps it to
/// the appropriate HTTP status code, and returns a consistent JSON
/// error envelope – never leaking stack traces in production.
/// </summary>
public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IWebHostEnvironment _env;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IWebHostEnvironment env)
    {
        _next   = next;
        _logger = logger;
        _env    = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        _logger.LogError(exception,
            "Unhandled exception on {Method} {Path} – {Message}",
            context.Request.Method,
            context.Request.Path,
            exception.Message);

        var (statusCode, title, errors) = exception switch
        {
            NotFoundException ex =>
                (HttpStatusCode.NotFound, ex.Message, (IDictionary<string, string[]>?)null),

            ValidationException ex =>
                (HttpStatusCode.BadRequest, "One or more validation errors occurred.", ex.Errors),

            BusinessRuleException ex =>
                (HttpStatusCode.UnprocessableEntity, ex.Message, null),

            ScheduleConflictException ex =>
                (HttpStatusCode.Conflict, ex.Message, null),

            ForbiddenAccessException ex =>
                (HttpStatusCode.Forbidden, ex.Message, null),

            UnauthorizedAccessException =>
                (HttpStatusCode.Unauthorized, "Authentication is required.", null),

            InvalidOperationException ex =>
                (HttpStatusCode.UnprocessableEntity, ex.Message, null),

            _ =>
                (HttpStatusCode.InternalServerError,
                 _env.IsDevelopment() ? exception.Message : "An unexpected error occurred.",
                 null)
        };

        context.Response.ContentType = "application/json";
        context.Response.StatusCode  = (int)statusCode;

        var body = new ErrorResponse(
            Status:  (int)statusCode,
            Title:   title,
            Errors:  errors,
            TraceId: context.TraceIdentifier,
            // Only include stack trace in development
            Detail:  _env.IsDevelopment() ? exception.StackTrace : null);

        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        });

        await context.Response.WriteAsync(json);
    }
}

/// <summary>Standardised error response envelope.</summary>
internal sealed record ErrorResponse(
    int                               Status,
    string                            Title,
    IDictionary<string, string[]>?    Errors,
    string                            TraceId,
    string?                           Detail);

/// <summary>Extension method for clean registration in Program.cs.</summary>
public static class GlobalExceptionMiddlewareExtensions
{
    /// <summary>Registers the global exception handling middleware.</summary>
    public static IApplicationBuilder UseGlobalExceptionHandler(this IApplicationBuilder app)
        => app.UseMiddleware<GlobalExceptionMiddleware>();
}
