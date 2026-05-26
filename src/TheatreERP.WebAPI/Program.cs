using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using QuestPDF.Infrastructure;
using Serilog;
using TheatreERP.Application;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Infrastructure;
using TheatreERP.Infrastructure.BackgroundServices;
using TheatreERP.Infrastructure.Data.Seed;
using TheatreERP.Infrastructure.DependencyInjection;
using TheatreERP.WebAPI.Extensions;
using TheatreERP.WebAPI.Middleware;
using TheatreERP.WebAPI.Services;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    Log.Information("Theatre ERP API starting…");

    var builder = WebApplication.CreateBuilder(args);

    // Override connection string from DATABASE_URL environment variable if present.
    // Replit supplies a URI (postgresql://user:pass@host/db?sslmode=…);
    // Npgsql requires a key=value string, so we parse the URI manually.
    var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
    if (!string.IsNullOrEmpty(databaseUrl))
    {
        try
        {
            var uri      = new Uri(databaseUrl);
            var userInfo = uri.UserInfo.Split(':', 2);
            var host     = uri.Host;
            var port     = uri.Port > 0 ? uri.Port : 5432;
            var database = uri.AbsolutePath.TrimStart('/');
            var username = Uri.UnescapeDataString(userInfo[0]);
            var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;

            // Replit's internal DB connections don't require SSL; disable to avoid cert errors.
            var connStr = $"Host={host};Port={port};Database={database};" +
                          $"Username={username};Password={password};" +
                          "SSL Mode=Disable";

            builder.Configuration["ConnectionStrings:DefaultConnection"] = connStr;

            Log.Information("Parsed DATABASE_URL → Host={Host} Database={Database}", host, database);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not parse DATABASE_URL as URI; using value as-is.");
            builder.Configuration["ConnectionStrings:DefaultConnection"] = databaseUrl;
        }
    }

    builder.Host.UseSerilog((ctx, services, config) =>
        config
            .ReadFrom.Configuration(ctx.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .WriteTo.File(
                path:                  "logs/theatre-erp-.log",
                rollingInterval:       RollingInterval.Day,
                retainedFileCountLimit: 30));

    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);

    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, CurrentUserService>();

    builder.Services
        .AddControllers()
        .AddJsonOptions(opts =>
        {
            opts.JsonSerializerOptions.Converters.Add(
                new System.Text.Json.Serialization.JsonStringEnumConverter());
            opts.JsonSerializerOptions.DefaultIgnoreCondition =
                System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
        });

    builder.Services.AddSwaggerWithJwt();

    builder.Services.AddSignalRWithOptions();

    var allowedOrigins = builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? Array.Empty<string>();

    builder.Services.AddCors(options =>
    {
        options.AddPolicy("DefaultCorsPolicy", policy =>
            policy
                .WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials());

        options.AddPolicy("SwaggerPolicy", policy =>
            policy
                .AllowAnyOrigin()
                .AllowAnyHeader()
                .AllowAnyMethod());
    });

    var permitLimit   = builder.Configuration.GetValue("RateLimiting:PermitLimit",   100);
    var windowSeconds = builder.Configuration.GetValue("RateLimiting:WindowSeconds",  60);

    builder.Services.AddRateLimiter(options =>
    {
        options.AddFixedWindowLimiter("GlobalFixedWindow", o =>
        {
            o.PermitLimit          = permitLimit;
            o.Window               = TimeSpan.FromSeconds(windowSeconds);
            o.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            o.QueueLimit           = 5;
        });

        options.AddFixedWindowLimiter("AuthRateLimit", o =>
        {
            o.PermitLimit = 10;
            o.Window      = TimeSpan.FromMinutes(1);
            o.QueueLimit  = 0;
        });

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    });

    builder.Services.AddFirebaseNotifications(builder.Configuration);
    builder.Services.AddPdfServices();
    builder.Services.AddHostedService<RehearsalReminderWorker>();
    builder.Services.AddHealthChecks();

    // Bind to 0.0.0.0:5000 for Replit preview
    builder.WebHost.UseUrls("http://0.0.0.0:5000");

    var app = builder.Build();

    app.UseGlobalExceptionHandler();

    app.UseSerilogRequestLogging(opts =>
    {
        opts.MessageTemplate =
            "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
    });

    app.UseSwaggerWithUi();
    app.UseCors(app.Environment.IsDevelopment() ? "SwaggerPolicy" : "DefaultCorsPolicy");
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers()
        .RequireRateLimiting("GlobalFixedWindow");

    app.MapRehearsalHub();
    app.MapHealthChecks("/health");

    await DatabaseSeeder.SeedAsync(app.Services);

    Log.Information("Theatre ERP API initialised. Listening for requests.");

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Theatre ERP API failed to start.");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

public partial class Program { }
