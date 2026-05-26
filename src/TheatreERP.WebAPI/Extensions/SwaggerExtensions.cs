using Microsoft.OpenApi.Models;

namespace TheatreERP.WebAPI.Extensions;

/// <summary>
/// Registers and configures Swagger / OpenAPI with JWT bearer support.
/// </summary>
public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerWithJwt(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title       = "Theatre ERP – Rehearsal Scheduling API",
                Version     = "v1",
                Description = "Opera & Ballet Theatre rehearsal scheduling ERP backend.\n\n" +
                              "**Approval workflow:** Create (Pending) → Approve/Reject (Admin/Director) → " +
                              "Start (Conductor) → Complete.",
                Contact = new OpenApiContact
                {
                    Name  = "Theatre ERP Team",
                    Email = "erp@theatre.example.com"
                }
            });

            // JWT bearer definition
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name         = "Authorization",
                Type         = SecuritySchemeType.Http,
                Scheme       = "bearer",
                BearerFormat = "JWT",
                In           = ParameterLocation.Header,
                Description  = "Enter your JWT token. Example: eyJhbGci..."
            });

            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id   = "Bearer"
                        }
                    },
                    Array.Empty<string>()
                }
            });

            // Include XML comments if generated
            var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
            var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
            if (File.Exists(xmlPath))
                options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
        });

        return services;
    }

    public static IApplicationBuilder UseSwaggerWithUi(this IApplicationBuilder app)
    {
        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "Theatre ERP v1");
            options.RoutePrefix   = string.Empty;         // serve at root "/"
            options.DocumentTitle = "Theatre ERP API";
            options.EnableDeepLinking();
            options.DisplayRequestDuration();
        });

        return app;
    }
}
