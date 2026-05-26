using AutoMapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Application.DTOs;
using TheatreERP.Domain.Entities;
using TheatreERP.Domain.Exceptions;
using TheatreERP.Infrastructure.Data;
using TheatreERP.Infrastructure.JWT;

namespace TheatreERP.Infrastructure.Identity;

/// <summary>
/// Concrete <see cref="IAuthService"/> implementation.
///
/// <para>Security contract:</para>
/// <list type="bullet">
///   <item>Login never issues a JWT when <c>IsFirstLogin == true</c>.
///         A <see cref="FirstLoginResponse"/> is returned instead.</item>
///   <item><see cref="ChangeDefaultPasswordAsync"/> is the only way to clear the
///         <c>IsFirstLogin</c> flag and obtain a real access token for the first time.</item>
///   <item>Public registration is deliberately absent.  All accounts are created
///         via <c>CreateUserCommandHandler</c> (Admin-only endpoint).</item>
/// </list>
/// </summary>
public sealed class AuthService : IAuthService
{
    private readonly UserManager<AppUser> _userManager;
    private readonly IJwtTokenGenerator  _jwtGenerator;
    private readonly IMapper             _mapper;
    private readonly JwtSettings         _jwtSettings;
    private readonly TheatreDbContext    _db;

    public AuthService(
        UserManager<AppUser>  userManager,
        IJwtTokenGenerator    jwtGenerator,
        IMapper               mapper,
        IOptions<JwtSettings> jwtSettings,
        TheatreDbContext      db)
    {
        _userManager  = userManager;
        _jwtGenerator = jwtGenerator;
        _mapper       = mapper;
        _jwtSettings  = jwtSettings.Value;
        _db           = db;
    }

    // ── Login ──────────────────────────────────────────────────────────────────

    /// <inheritdoc/>
    /// <remarks>
    /// Returns <see cref="FirstLoginResponse"/> when <c>IsFirstLogin == true</c>.
    /// Returns <see cref="TokenResponse"/> with full JWT pair when the user has
    /// already changed their default password.
    /// </remarks>
    public async Task<object> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email)
            ?? throw new BusinessRuleException("Invalid email or password.");

        if (user.IsDeleted)
            throw new BusinessRuleException("This account no longer exists.");

        if (!user.IsActive)
            throw new BusinessRuleException(
                "This account has been deactivated. Please contact the administrator.");

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
            throw new BusinessRuleException("Invalid email or password.");

        // ── CRITICAL SECURITY GATE ─────────────────────────────────────────────
        // When the user is logging in for the first time with a temporary password
        // assigned by an administrator, we MUST NOT issue any tokens.
        // The client application must redirect to the change-password screen.
        if (user.IsFirstLogin)
        {
            return new FirstLoginResponse(
                MustChangePassword: true,
                Message: "First login detected. You must change your default password " +
                         "before an access token can be issued.");
        }

        // ── Normal login path – issue token pair ───────────────────────────────
        return await IssueTokenPairAsync(user, ct);
    }

    // ── Change default password ────────────────────────────────────────────────

    /// <inheritdoc/>
    public async Task<TokenResponse> ChangeDefaultPasswordAsync(
        ChangeDefaultPasswordRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email)
            ?? throw new BusinessRuleException("Account not found.");

        if (user.IsDeleted)
            throw new BusinessRuleException("This account no longer exists.");

        if (!user.IsActive)
            throw new BusinessRuleException(
                "This account has been deactivated. Please contact the administrator.");

        // Verify the current temporary password before allowing any change.
        if (!await _userManager.CheckPasswordAsync(user, request.CurrentPassword))
            throw new BusinessRuleException(
                "The current password you entered is incorrect.");

        // Enforce that the new password is different from the current one.
        if (request.CurrentPassword == request.NewPassword)
            throw new BusinessRuleException(
                "Your new password must be different from your current password.");

        // Change the password via Identity (validates policy rules automatically).
        var changeResult = await _userManager.ChangePasswordAsync(
            user, request.CurrentPassword, request.NewPassword);

        if (!changeResult.Succeeded)
        {
            var errors = changeResult.Errors
                .ToDictionary(e => e.Code, e => new[] { e.Description });
            throw new ValidationException(errors);
        }

        // ── Clear the first-login flag ─────────────────────────────────────────
        // This is the ONLY place in the entire codebase where IsFirstLogin
        // is set to false. It is done atomically with the password change.
        user.IsFirstLogin = false;
        user.UpdatedAt    = DateTime.UtcNow;

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            var errors = updateResult.Errors
                .ToDictionary(e => e.Code, e => new[] { e.Description });
            throw new ValidationException(errors);
        }

        // Issue a full token pair so the user lands in the app immediately.
        return await IssueTokenPairAsync(user, ct);
    }

    // ── Refresh token ──────────────────────────────────────────────────────────

    /// <inheritdoc/>
    public async Task<TokenResponse> RefreshTokenAsync(
        RefreshTokenRequest request, CancellationToken ct = default)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.RefreshToken == request.RefreshToken, ct)
            ?? throw new BusinessRuleException("Refresh token is invalid.");

        if (user.RefreshTokenExpiresAt is null || user.RefreshTokenExpiresAt < DateTime.UtcNow)
            throw new BusinessRuleException("Refresh token has expired. Please log in again.");

        // Paranoia check: never issue tokens for a first-login account via refresh path.
        if (user.IsFirstLogin)
            throw new BusinessRuleException(
                "Password change is required before tokens can be issued.");

        return await IssueTokenPairAsync(user, ct);
    }

    // ── Logout ─────────────────────────────────────────────────────────────────

    /// <inheritdoc/>
    public async Task LogoutAsync(string userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null) return;

        user.RefreshToken          = null;
        user.RefreshTokenExpiresAt = null;
        await _userManager.UpdateAsync(user);
    }

    // ── Private helpers ────────────────────────────────────────────────────────

    /// <summary>
    /// Mints a new JWT + refresh token pair, persists the refresh token,
    /// and returns the full <see cref="TokenResponse"/> DTO.
    /// </summary>
    private async Task<TokenResponse> IssueTokenPairAsync(AppUser user, CancellationToken ct)
    {
        var accessToken  = _jwtGenerator.GenerateToken(user.Id, user.Email!, user.Role.ToString());
        var refreshToken = _jwtGenerator.GenerateRefreshToken();
        var expiresAt    = _jwtGenerator.GetAccessTokenExpiry();

        user.RefreshToken          = refreshToken;
        user.RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.RefreshTokenExpiryDays);
        await _userManager.UpdateAsync(user);

        return new TokenResponse(
            AccessToken:  accessToken,
            RefreshToken: refreshToken,
            ExpiresAt:    expiresAt,
            User:         _mapper.Map<UserDto>(user));
    }
}
