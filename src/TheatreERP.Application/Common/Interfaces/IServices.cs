using TheatreERP.Application.DTOs;

namespace TheatreERP.Application.Common.Interfaces;

/// <summary>
/// Authentication service contract covering login, first-login password change,
/// token refresh, and logout operations.
/// Public registration is intentionally absent – this is a closed ERP where
/// all accounts are created exclusively by administrators.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Validates credentials. If <c>IsFirstLogin</c> is true, returns a
    /// <c>FirstLoginResponse</c> (no tokens issued). Otherwise returns a full
    /// <c>TokenResponse</c> with JWT and refresh token.
    /// </summary>
    Task<object> LoginAsync(LoginRequest request, CancellationToken ct = default);

    /// <summary>
    /// Creates a new user account (admin-only operation in the UI).
    /// Returns a UserDto with the newly created user information.
    /// </summary>
    Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken ct = default);

    /// <summary>
    /// Verifies the current temporary password, replaces it with the new one,
    /// and sets <c>IsFirstLogin = false</c>. Returns a full token pair on success
    /// so the user lands immediately in the app after their first password change.
    /// </summary>
    Task<TokenResponse> ChangeDefaultPasswordAsync(
        ChangeDefaultPasswordRequest request, CancellationToken ct = default);

    /// <summary>Exchanges a valid refresh token for a fresh JWT + refresh-token pair.</summary>
    Task<TokenResponse> RefreshTokenAsync(
        RefreshTokenRequest request,
        CancellationToken ct = default);

    /// <summary>Invalidates the refresh token, effectively logging the user out.</summary>
    Task LogoutAsync(string userId, CancellationToken ct = default);
}

/// <summary>
/// JWT generation service contract.
/// </summary>
public interface IJwtTokenGenerator
{
    /// <summary>Creates a signed JWT for the given identity claims.</summary>
    string GenerateToken(
        string userId,
        string email,
        string role,
        IEnumerable<string>? additionalClaims = null);

    /// <summary>Generates a cryptographically secure opaque refresh token.</summary>
    string GenerateRefreshToken();

    /// <summary>Returns the UTC expiry date/time for a newly issued access token.</summary>
    DateTime GetAccessTokenExpiry();
}

/// <summary>
/// Provides access to the identity of the currently authenticated caller.
/// Implemented in the WebAPI layer from HttpContext.
/// </summary>
public interface ICurrentUser
{
    /// <summary>Identity user ID of the authenticated caller, or <c>null</c> if anonymous.</summary>
    string? UserId { get; }

    /// <summary>Email of the authenticated caller.</summary>
    string? Email { get; }

    /// <summary>Role claim value of the authenticated caller.</summary>
    string? Role { get; }

    /// <summary>Returns <c>true</c> when the caller has been authenticated.</summary>
    bool IsAuthenticated { get; }
}
