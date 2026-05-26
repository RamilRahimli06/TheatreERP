using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheatreERP.Application.Common.Models;
using TheatreERP.Application.DTOs;
using TheatreERP.Application.Features.Users.Commands;
using TheatreERP.Application.Features.Users.Queries;
using TheatreERP.Domain.Enums;

namespace TheatreERP.WebAPI.Controllers;

/// <summary>
/// Admin panel endpoints for user management and UI data provisioning.
///
/// <para>Access model:</para>
/// <list type="bullet">
///   <item>All write operations require the <c>Administrator</c> role.</item>
///   <item>Read operations for UI data (roles, grouped users) allow
///         <c>ConductorOrAbove</c> so scheduling screens can populate
///         their participant multi-select.</item>
/// </list>
/// </summary>
[Tags("User Management")]
[Authorize]
public sealed class UsersController : BaseApiController
{
    // ── POST /api/users ───────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new staff account with a temporary password.
    /// </summary>
    /// <remarks>
    /// Restricted to the <c>Administrator</c> role only.
    ///
    /// The created account will have <c>IsFirstLogin = true</c> enforced
    /// server-side regardless of any client input.
    /// The new user must call <c>POST /api/auth/change-default-password</c>
    /// on first login to receive a JWT and access the system.
    ///
    /// Creating additional <c>Administrator</c> accounts via this endpoint
    /// is intentionally blocked. Use the database seeder for that purpose.
    /// </remarks>
    /// <response code="201">User account created. Temporary password must be communicated out-of-band.</response>
    /// <response code="400">Validation errors in the request.</response>
    /// <response code="401">Not authenticated.</response>
    /// <response code="403">Caller does not have the Administrator role.</response>
    /// <response code="422">Email already registered or business rule violation.</response>
    [HttpPost]
    [Authorize(Roles = "Administrator")]
    [ProducesResponseType(typeof(ApiResponse<AdminUserDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateUser(
        [FromBody] CreateUserRequest request,
        CancellationToken ct)
    {
        var result = await Mediator.Send(new CreateUserCommand(request), ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    // ── GET /api/users ────────────────────────────────────────────────────────

    /// <summary>
    /// Returns a paginated, optionally filtered list of all users for the admin table.
    /// </summary>
    /// <param name="pageNumber">1-based page index (default: 1).</param>
    /// <param name="pageSize">Items per page, max 100 (default: 20).</param>
    /// <param name="search">Optional free-text search across name and email.</param>
    /// <param name="role">Optional filter by specific role.</param>
    /// <response code="200">Paged list of user admin profiles returned.</response>
    [HttpGet]
    [Authorize(Roles = "Administrator")]
    [ProducesResponseType(typeof(ApiResponse<PagedResponse<AdminUserDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetUsers(
        [FromQuery] int       pageNumber = 1,
        [FromQuery] int       pageSize   = 20,
        [FromQuery] string?   search     = null,
        [FromQuery] UserRole? role       = null,
        CancellationToken ct = default)
    {
        var result = await Mediator.Send(
            new GetUsersQuery(pageNumber, pageSize, search, role), ct);
        return Ok(result);
    }

    // ── GET /api/users/{id} ───────────────────────────────────────────────────

    /// <summary>
    /// Returns a single user's admin profile by their Identity user ID.
    /// </summary>
    /// <param name="id">The Identity user ID (string).</param>
    /// <response code="200">User profile returned.</response>
    /// <response code="404">User not found.</response>
    [HttpGet("{id}")]
    [Authorize(Roles = "Administrator")]
    [ProducesResponseType(typeof(ApiResponse<AdminUserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserById(string id, CancellationToken ct)
    {
        var result = await Mediator.Send(new GetUserByIdQuery(id), ct);
        return Ok(result);
    }

    // ── GET /api/users/roles ──────────────────────────────────────────────────

    /// <summary>
    /// Returns all available <see cref="UserRole"/> values as a JSON array.
    /// </summary>
    /// <remarks>
    /// Designed to populate the role-selection dropdown in the user creation form.
    /// The <c>Administrator</c> role is excluded from the list because additional admin
    /// accounts cannot be created via the API.
    ///
    /// Each item contains:
    /// <list type="bullet">
    ///   <item><c>value</c>       – integer enum value sent back in POST requests.</item>
    ///   <item><c>name</c>        – raw enum name used in role policies.</item>
    ///   <item><c>displayName</c> – human-readable label for the UI.</item>
    /// </list>
    /// </remarks>
    /// <response code="200">List of assignable roles returned.</response>
    [HttpGet("roles")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(typeof(ApiResponse<IEnumerable<RoleOptionDto>>), StatusCodes.Status200OK)]
    public IActionResult GetRoles()
    {
        // Administrator is excluded – see CreateUserCommandValidator for the matching rule.
        var roles = Enum.GetValues<UserRole>()
            .Where(r => r != UserRole.Administrator)
            .Select(r => new RoleOptionDto(
                Value:       (int)r,
                Name:        r.ToString(),
                DisplayName: ToDisplayName(r)))
            .ToList();

        return Ok(ApiResponse<IEnumerable<RoleOptionDto>>.Success(
            roles,
            $"{roles.Count} assignable role(s) returned."));
    }

    // ── GET /api/users/grouped-by-role ────────────────────────────────────────

    /// <summary>
    /// Returns all active users grouped by their role.
    /// </summary>
    /// <remarks>
    /// Designed to populate the categorised participant multi-select in the
    /// rehearsal scheduling form. Only active, non-deleted users are included.
    ///
    /// Response shape:
    /// <code>
    /// {
    ///   "Conductors":          [ { "id": "...", "fullName": "...", ... } ],
    ///   "Directors":           [ ... ],
    ///   "Artists / Vocalists": [ ... ],
    ///   "Administrative Staff":[ ... ]
    /// }
    /// </code>
    /// </remarks>
    /// <response code="200">Dictionary of role → user list returned.</response>
    [HttpGet("grouped-by-role")]
    [Authorize(Policy = "ConductorOrAbove")]
    [ProducesResponseType(
        typeof(ApiResponse<Dictionary<string, List<UserDto>>>),
        StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsersGroupedByRole(CancellationToken ct)
    {
        var result = await Mediator.Send(new GetUsersGroupedByRoleQuery(), ct);
        return Ok(result);
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    /// <summary>
    /// Returns a UI-friendly display name for each role.
    /// Kept in the presentation layer because it is purely a display concern.
    /// </summary>
    private static string ToDisplayName(UserRole role) => role switch
    {
        UserRole.Conductor => "Conductor",
        UserRole.Director  => "Director / Stage Director",
        UserRole.Artist    => "Artist / Vocalist",
        UserRole.Staff     => "Administrative Staff",
        _                  => role.ToString()
    };
}
