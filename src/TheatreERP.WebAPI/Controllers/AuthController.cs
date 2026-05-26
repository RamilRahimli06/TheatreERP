using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Application.Common.Models;
using TheatreERP.Application.DTOs;
using TheatreERP.Application.Features.Auth.Commands;

namespace TheatreERP.WebAPI.Controllers;

/// <summary>
/// Handles authentication for the closed Theatre ERP system.
///
/// <para>Design decision – no public registration endpoint:</para>
/// This is an enterprise ERP with a closed user base.
/// All accounts are created exclusively by administrators via
/// <c>POST /api/users</c> (UsersController).
/// Self-registration would be a critical security vulnerability in this context.
///
/// <para>First-login workflow:</para>
/// <list type="number">
///   <item>Admin creates account via <c>POST /api/users</c> with a temporary password.</item>
///   <item>User calls <c>POST /api/auth/login</c> → receives <c>{ mustChangePassword: true }</c>, no JWT.</item>
///   <item>User calls <c>POST /api/auth/change-default-password</c> → receives full JWT pair.</item>
///   <item>All subsequent logins follow the normal <c>POST /api/auth/login</c> → JWT flow.</item>
/// </list>
/// </summary>
[Tags("Authentication")]
public sealed class AuthController : BaseApiController
{
    private readonly ICurrentUser _currentUser;

    public AuthController(ICurrentUser currentUser) => _currentUser = currentUser;

    // ── POST /api/auth/login ──────────────────────────────────────────────────

    /// <summary>
    /// Authenticates a user using their email and password.
    /// </summary>
    /// <remarks>
    /// <b>First-login behaviour:</b> When a user logs in for the first time
    /// using their administrator-assigned temporary password, no JWT is issued.
    /// The response payload will contain <c>{ "mustChangePassword": true, "message": "..." }</c>.
    /// The client must redirect the user to the change-password screen and call
    /// <c>POST /api/auth/change-default-password</c> before any protected
    /// resources can be accessed.
    ///
    /// <b>Normal behaviour:</b> After the password has been changed, this endpoint
    /// returns a signed JWT access token and a refresh token.
    /// Pass the access token as <c>Authorization: Bearer &lt;token&gt;</c>.
    /// </remarks>
    /// <response code="200">
    /// Either a <c>TokenResponse</c> (normal login) or a
    /// <c>FirstLoginResponse</c> with <c>mustChangePassword: true</c>.
    /// </response>
    /// <response code="400">Validation error in request body.</response>
    /// <response code="422">Invalid credentials or deactivated account.</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new LoginCommand(request), ct);
        return Ok(result);
    }

    // ── POST /api/auth/change-default-password ────────────────────────────────

    /// <summary>
    /// Changes a user's administrator-assigned temporary password.
    /// </summary>
    /// <remarks>
    /// This endpoint is intentionally <b>anonymous</b> because the user does not
    /// possess a JWT yet (it is their first login).
    ///
    /// On success, the user's <c>IsFirstLogin</c> flag is set to <c>false</c> and
    /// a full JWT + refresh token pair is returned, so the client can redirect
    /// the user directly into the application without a second login call.
    ///
    /// <b>Security note:</b> Rate-limit this endpoint aggressively in production.
    /// </remarks>
    /// <response code="200">Password changed; full JWT pair returned.</response>
    /// <response code="400">Validation error in request body.</response>
    /// <response code="422">Incorrect current password or business rule violation.</response>
    [HttpPost("change-default-password")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<TokenResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ChangeDefaultPassword(
        [FromBody] ChangeDefaultPasswordRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new ChangeDefaultPasswordCommand(request), ct);
        return Ok(result);
    }

    // ── POST /api/auth/refresh ────────────────────────────────────────────────

    /// <summary>
    /// Exchanges a valid refresh token for a new access token pair.
    /// </summary>
    /// <response code="200">New token pair issued.</response>
    /// <response code="422">Refresh token invalid or expired.</response>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<TokenResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RefreshToken(
        [FromBody] RefreshTokenRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new RefreshTokenCommand(request), ct);
        return Ok(result);
    }

    // ── POST /api/auth/logout ─────────────────────────────────────────────────

    /// <summary>
    /// Invalidates the current user's refresh token, ending the session server-side.
    /// The client must also discard the access token from local storage.
    /// </summary>
    /// <response code="200">Logged out successfully.</response>
    /// <response code="401">Not authenticated.</response>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var result = await Mediator.Send(new LogoutCommand(_currentUser.UserId!), ct);
        return Ok(result);
    }
}
