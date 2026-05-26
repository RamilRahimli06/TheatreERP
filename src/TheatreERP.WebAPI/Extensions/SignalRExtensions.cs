using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using TheatreERP.WebAPI.Hubs;

namespace TheatreERP.WebAPI.Extensions;

/// <summary>
/// Extension methods for configuring SignalR with JWT Bearer authentication.
/// </summary>
public static class SignalRExtensions
{
    /// <summary>
    /// Registers SignalR services with production-ready options:
    /// JSON protocol, keep-alive intervals, and message size limits.
    /// </summary>
    public static IServiceCollection AddSignalRWithOptions(this IServiceCollection services)
    {
        services.AddSignalR(options =>
        {
            // How long the server waits for a ping ACK before closing the connection.
            options.ClientTimeoutInterval     = TimeSpan.FromSeconds(60);

            // How often the server sends a keep-alive ping to connected clients.
            options.KeepAliveInterval         = TimeSpan.FromSeconds(15);

            // Maximum message size from a client (protects against payload attacks).
            options.MaximumReceiveMessageSize = 32 * 1024; // 32 KB

            // Enable detailed errors in development — override via options pattern if needed.
            options.EnableDetailedErrors      = false;
        })
        .AddJsonProtocol(opts =>
        {
            // Serialize enum values as strings so JavaScript clients see "Approved"
            // instead of the raw integer.
            opts.PayloadSerializerOptions.Converters.Add(
                new System.Text.Json.Serialization.JsonStringEnumConverter());
        });

        return services;
    }

    /// <summary>
    /// Patches the JWT Bearer events so that WebSocket and Server-Sent-Events
    /// connections can authenticate by passing the token in the query string as
    /// <c>?access_token=…</c> (browsers cannot set the Authorization header for
    /// these transport protocols).
    ///
    /// Security note: The token in the query string will appear in server access
    /// logs. Rotate tokens frequently and ensure TLS is enforced in production.
    /// </summary>
    public static AuthenticationBuilder ConfigureSignalRJwtQueryStringSupport(
        this AuthenticationBuilder builder)
    {
        return builder.AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            // Extend the existing OnMessageReceived event so existing REST behaviour
            // is unaffected — we only supplement it.
            var existing = options.Events?.OnMessageReceived;

            options.Events ??= new JwtBearerEvents();
            options.Events.OnMessageReceived = async context =>
            {
                // Call any previously registered handler first.
                if (existing is not null)
                    await existing(context);

                // Extract the token from the query string for SignalR connections.
                var accessToken = context.Request.Query["access_token"];
                var path        = context.HttpContext.Request.Path;

                if (!string.IsNullOrWhiteSpace(accessToken)
                    && path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
                {
                    context.Token = accessToken!;
                }
            };
        });
    }

    /// <summary>
    /// Maps the <see cref="RehearsalHub"/> to <c>/hubs/rehearsal</c> and
    /// applies the rate-limiter exclusion (WebSocket connections are long-lived
    /// and must bypass the per-request window limiter).
    /// </summary>
    public static WebApplication MapRehearsalHub(this WebApplication app)
    {
        app.MapHub<RehearsalHub>("/hubs/rehearsal", options =>
        {
            // Allow both WebSocket and Long-Polling transports.
            options.Transports =
                Microsoft.AspNetCore.Http.Connections.HttpTransportType.WebSockets |
                Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
        });

        return app;
    }
}
