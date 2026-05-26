using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TheatreERP.Application.Common.Interfaces;

namespace TheatreERP.Infrastructure.JWT;

/// <summary>
/// Strongly-typed settings bound from the <c>JwtSettings</c> section
/// of <c>appsettings.json</c>.
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "JwtSettings";

    /// <summary>Symmetric signing secret – minimum 32 characters in production.</summary>
    public string Secret { get; init; } = string.Empty;

    /// <summary>Token issuer URI, e.g. "https://theatre-erp.com".</summary>
    public string Issuer { get; init; } = string.Empty;

    /// <summary>Comma-separated list of valid token audiences.</summary>
    public string Audience { get; init; } = string.Empty;

    /// <summary>Access token lifetime in minutes.</summary>
    public int AccessTokenExpiryMinutes { get; init; } = 60;

    /// <summary>Refresh token lifetime in days.</summary>
    public int RefreshTokenExpiryDays { get; init; } = 7;
}

/// <summary>
/// Generates signed JWTs and opaque refresh tokens.
/// Registered as <c>Scoped</c> so that it can be unit-tested via the interface.
/// </summary>
public sealed class JwtTokenGenerator : IJwtTokenGenerator
{
    private readonly JwtSettings _settings;

    public JwtTokenGenerator(IOptions<JwtSettings> settings)
        => _settings = settings.Value;

    /// <inheritdoc/>
    public string GenerateToken(
        string userId,
        string email,
        string role,
        IEnumerable<string>? additionalClaims = null)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub,   userId),
            new(JwtRegisteredClaimNames.Email, email),
            new(JwtRegisteredClaimNames.Jti,   Guid.NewGuid().ToString()),
            new(ClaimTypes.Role,               role)
        };

        if (additionalClaims is not null)
            claims.AddRange(additionalClaims.Select(c => new Claim("custom", c)));

        var key         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer:             _settings.Issuer,
            audience:           _settings.Audience,
            claims:             claims,
            notBefore:          DateTime.UtcNow,
            expires:            GetAccessTokenExpiry(),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <inheritdoc/>
    public string GenerateRefreshToken()
    {
        var bytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes);
    }

    /// <inheritdoc/>
    public DateTime GetAccessTokenExpiry()
        => DateTime.UtcNow.AddMinutes(_settings.AccessTokenExpiryMinutes);
}
