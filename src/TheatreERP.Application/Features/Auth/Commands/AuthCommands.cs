using FluentValidation;
using MediatR;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Application.Common.Models;
using TheatreERP.Application.DTOs;

namespace TheatreERP.Application.Features.Auth.Commands;

// ═════════════════════════════════════════════════════════════════════════════
// LOGIN
// NOTE: The handler returns object because the response is polymorphic:
//   - FirstLoginResponse  when IsFirstLogin == true  (no tokens issued)
//   - TokenResponse       when IsFirstLogin == false (full JWT pair)
// The IsFirstLogin gate lives in IAuthService.LoginAsync so that it is
// enforced even if someone bypasses the MediatR pipeline.
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Validates credentials and either returns a first-login challenge
/// (no tokens) or a full JWT pair, depending on <c>IsFirstLogin</c>.
/// </summary>
public record LoginCommand(LoginRequest Request) : IRequest<ApiResponse<object>>;

public sealed class LoginCommandHandler : IRequestHandler<LoginCommand, ApiResponse<object>>
{
    private readonly IAuthService _authService;

    public LoginCommandHandler(IAuthService authService) => _authService = authService;

    public async Task<ApiResponse<object>> Handle(LoginCommand command, CancellationToken ct)
    {
        // AuthService.LoginAsync enforces the IsFirstLogin gate:
        //   • IsFirstLogin == true  → returns FirstLoginResponse (MustChangePassword = true, no JWT)
        //   • IsFirstLogin == false → returns TokenResponse with full JWT + refresh pair
        var result = await _authService.LoginAsync(command.Request, ct);

        if (result is FirstLoginResponse)
        {
            return ApiResponse<object>.Success(
                result,
                "First login detected. Password change required before access is granted.");
        }

        return ApiResponse<object>.Success(result, "Logged in successfully.");
    }
}

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Request.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Email format is invalid.");

        RuleFor(x => x.Request.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(6).WithMessage("Password must be at least 6 characters.");
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// CHANGE DEFAULT PASSWORD
// Accessible anonymously – the user does not possess a JWT yet.
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Verifies the temporary password, replaces it with the caller's chosen password,
/// clears <c>IsFirstLogin</c>, and returns a full JWT pair so the user enters the
/// application immediately without a second login call.
/// </summary>
public record ChangeDefaultPasswordCommand(ChangeDefaultPasswordRequest Request)
    : IRequest<ApiResponse<TokenResponse>>;

public sealed class ChangeDefaultPasswordCommandHandler
    : IRequestHandler<ChangeDefaultPasswordCommand, ApiResponse<TokenResponse>>
{
    private readonly IAuthService _authService;

    public ChangeDefaultPasswordCommandHandler(IAuthService authService)
        => _authService = authService;

    public async Task<ApiResponse<TokenResponse>> Handle(
        ChangeDefaultPasswordCommand command, CancellationToken ct)
    {
        // AuthService.ChangeDefaultPasswordAsync:
        //   1. Verifies CurrentPassword via UserManager.CheckPasswordAsync
        //   2. Calls UserManager.ChangePasswordAsync (enforces Identity password policy)
        //   3. Sets user.IsFirstLogin = false and persists via UserManager.UpdateAsync
        //   4. Returns a full TokenResponse so the client can proceed immediately
        var result = await _authService.ChangeDefaultPasswordAsync(command.Request, ct);

        return ApiResponse<TokenResponse>.Success(
            result,
            "Password changed successfully. You are now logged in.");
    }
}

public sealed class ChangeDefaultPasswordCommandValidator
    : AbstractValidator<ChangeDefaultPasswordCommand>
{
    public ChangeDefaultPasswordCommandValidator()
    {
        RuleFor(x => x.Request.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Email format is invalid.");

        RuleFor(x => x.Request.CurrentPassword)
            .NotEmpty().WithMessage("Current password is required.");

        RuleFor(x => x.Request.NewPassword)
            .NotEmpty().WithMessage("New password is required.")
            .MinimumLength(8).WithMessage("New password must be at least 8 characters.")
            .Matches("[A-Z]").WithMessage("New password must contain at least one uppercase letter.")
            .Matches("[0-9]").WithMessage("New password must contain at least one digit.")
            .Matches("[^a-zA-Z0-9]")
            .WithMessage("New password must contain at least one special character.");

        RuleFor(x => x.Request)
            .Must(r => r.CurrentPassword != r.NewPassword)
            .WithMessage("New password must be different from the current password.")
            .When(x => !string.IsNullOrWhiteSpace(x.Request.CurrentPassword)
                     && !string.IsNullOrWhiteSpace(x.Request.NewPassword));
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// REFRESH TOKEN
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>Exchanges a valid refresh token for a fresh JWT + refresh-token pair.</summary>
public record RefreshTokenCommand(RefreshTokenRequest Request) : IRequest<ApiResponse<TokenResponse>>;

public sealed class RefreshTokenCommandHandler
    : IRequestHandler<RefreshTokenCommand, ApiResponse<TokenResponse>>
{
    private readonly IAuthService _authService;

    public RefreshTokenCommandHandler(IAuthService authService) => _authService = authService;

    public async Task<ApiResponse<TokenResponse>> Handle(
        RefreshTokenCommand command, CancellationToken ct)
    {
        var result = await _authService.RefreshTokenAsync(command.Request, ct);
        return ApiResponse<TokenResponse>.Success(result, "Token refreshed successfully.");
    }
}

public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
        RuleFor(x => x.Request.RefreshToken)
            .NotEmpty().WithMessage("Refresh token is required.");
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// LOGOUT
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>Invalidates the caller's refresh token, ending the session server-side.</summary>
public record LogoutCommand(string UserId) : IRequest<ApiResponse>;

public sealed class LogoutCommandHandler : IRequestHandler<LogoutCommand, ApiResponse>
{
    private readonly IAuthService _authService;

    public LogoutCommandHandler(IAuthService authService) => _authService = authService;

    public async Task<ApiResponse> Handle(LogoutCommand command, CancellationToken ct)
    {
        await _authService.LogoutAsync(command.UserId, ct);
        return ApiResponse.Success("Logged out successfully.");
    }
}
