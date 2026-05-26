using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using TheatreERP.Application.Common.Models;
using TheatreERP.Domain.Entities;
using TheatreERP.Domain.Exceptions;

namespace TheatreERP.Application.Features.Auth.Commands;

// ═════════════════════════════════════════════════════════════════════════════
// UPDATE DEVICE TOKEN  – called by mobile clients after FCM token refresh
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Persists (or clears) the FCM registration token for the current user.
/// Mobile clients should call this endpoint on every app launch because
/// FCM may rotate the token at any time.
/// </summary>
public record UpdateDeviceTokenCommand(string UserId, string? DeviceToken)
    : IRequest<ApiResponse>;

public sealed class UpdateDeviceTokenCommandHandler
    : IRequestHandler<UpdateDeviceTokenCommand, ApiResponse>
{
    private readonly UserManager<AppUser> _userManager;

    public UpdateDeviceTokenCommandHandler(UserManager<AppUser> userManager)
        => _userManager = userManager;

    public async Task<ApiResponse> Handle(
        UpdateDeviceTokenCommand command, CancellationToken ct)
    {
        var user = await _userManager.FindByIdAsync(command.UserId)
            ?? throw new NotFoundException(nameof(AppUser), command.UserId);

        user.DeviceToken = string.IsNullOrWhiteSpace(command.DeviceToken)
            ? null
            : command.DeviceToken.Trim();

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            var errors = result.Errors.ToDictionary(e => e.Code, e => new[] { e.Description });
            throw new TheatreERP.Domain.Exceptions.ValidationException(errors);
        }

        return ApiResponse.Success(command.DeviceToken is null
            ? "Device token cleared."
            : "Device token registered successfully.");
    }
}

public sealed class UpdateDeviceTokenCommandValidator
    : AbstractValidator<UpdateDeviceTokenCommand>
{
    public UpdateDeviceTokenCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("User ID is required.");

        RuleFor(x => x.DeviceToken)
            .MaximumLength(512).WithMessage("Device token must not exceed 512 characters.")
            .When(x => x.DeviceToken is not null);
    }
}
