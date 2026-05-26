using AutoMapper;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using TheatreERP.Application.Common.Behaviors;
using TheatreERP.Application.Common.Mappings;

namespace TheatreERP.Application;

/// <summary>
/// Extension method that registers all Application-layer services
/// into the DI container.
/// Call from <c>Program.cs</c>: <c>builder.Services.AddApplication()</c>.
/// </summary>
public static class ApplicationServiceRegistration
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // AutoMapper – configure and register Mapper manually to avoid dependency on
        // AutoMapper.Extensions.Microsoft.DependencyInjection overloads.
        // AutoMapper – scans this assembly for all Profile classes and registers IMapper
        services.AddAutoMapper(typeof(MappingProfile).Assembly);

        // FluentValidation – registers all AbstractValidator<T> from this assembly
        services.AddValidatorsFromAssembly(typeof(ApplicationServiceRegistration).Assembly);

        // MediatR – registers all IRequestHandler<,> from this assembly
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(ApplicationServiceRegistration).Assembly);

            // Register pipeline behaviors in execution order
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(PerformanceBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        });

        return services;
    }
}
