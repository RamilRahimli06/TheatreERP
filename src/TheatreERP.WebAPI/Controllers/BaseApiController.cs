using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace TheatreERP.WebAPI.Controllers;

/// <summary>
/// Base class for all API controllers.
/// Provides a pre-configured <see cref="IMediator"/> accessor and
/// shared route/attribute defaults.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public abstract class BaseApiController : ControllerBase
{
    private ISender? _mediator;

    /// <summary>
    /// Lazily resolved <see cref="ISender"/> from the DI container.
    /// Avoids constructor injection boilerplate in every derived controller.
    /// </summary>
    protected ISender Mediator =>
        _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();
}
