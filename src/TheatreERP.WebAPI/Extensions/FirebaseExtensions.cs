using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TheatreERP.WebAPI.Extensions;

public static class FirebaseExtensions
{
    /// <summary>
    /// Registers a placeholder Firebase notification integration.
    /// The real implementation lives in Infrastructure and is registered there.
    /// This method provides a safe no-op configuration when no concrete extension
    /// is available to avoid startup-time errors during builds or tests.
    /// </summary>
    public static IServiceCollection AddFirebaseNotifications(this IServiceCollection services, IConfiguration configuration)
    {
        // No-op placeholder: real registration occurs in Infrastructure project.
        // Keep method for backward compatibility with Program.cs.
        return services;
    }
}
