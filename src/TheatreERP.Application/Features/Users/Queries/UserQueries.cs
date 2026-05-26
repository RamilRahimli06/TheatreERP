using AutoMapper;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheatreERP.Application.Common.Models;
using TheatreERP.Application.DTOs;
using TheatreERP.Domain.Entities;
using TheatreERP.Domain.Enums;

namespace TheatreERP.Application.Features.Users.Queries;

// ═════════════════════════════════════════════════════════════════════════════
// GET ALL USERS  (paginated, for admin table)
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Returns a paginated list of all non-deleted users for the admin panel table.
/// Password hashes are never included in the DTO.
/// </summary>
public record GetUsersQuery(
    int       PageNumber   = 1,
    int       PageSize     = 20,
    string?   Search       = null,
    UserRole? RoleFilter   = null
) : IRequest<ApiResponse<PagedResponse<AdminUserDto>>>;

public sealed class GetUsersQueryHandler
    : IRequestHandler<GetUsersQuery, ApiResponse<PagedResponse<AdminUserDto>>>
{
    private readonly UserManager<AppUser> _userManager;
    private readonly IMapper              _mapper;

    public GetUsersQueryHandler(UserManager<AppUser> userManager, IMapper mapper)
    {
        _userManager = userManager;
        _mapper      = mapper;
    }

    public async Task<ApiResponse<PagedResponse<AdminUserDto>>> Handle(
        GetUsersQuery query, CancellationToken ct)
    {
        var usersQuery = _userManager.Users
            .AsNoTracking()
            .Where(u => !u.IsDeleted);

        if (query.RoleFilter.HasValue)
            usersQuery = usersQuery.Where(u => u.Role == query.RoleFilter.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var searchLower = query.Search.Trim().ToLower();
            usersQuery = usersQuery.Where(u =>
                u.FirstName.ToLower().Contains(searchLower) ||
                u.LastName.ToLower().Contains(searchLower)  ||
                (u.Email != null && u.Email.ToLower().Contains(searchLower)));
        }

        var totalCount = await usersQuery.CountAsync(ct);

        var users = await usersQuery
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return ApiResponse<PagedResponse<AdminUserDto>>.Success(new PagedResponse<AdminUserDto>
        {
            Items      = _mapper.Map<IReadOnlyList<AdminUserDto>>(users),
            TotalCount = totalCount,
            PageNumber = query.PageNumber,
            PageSize   = query.PageSize
        });
    }
}

// ═════════════════════════════════════════════════════════════════════════════
// GET USERS GROUPED BY ROLE  (for participant multi-select in rehearsal form)
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Fetches all active, non-deleted users and groups them by their role.
/// The result is designed to populate categorised multi-select dropdowns
/// in the rehearsal scheduling form (e.g. "Conductors", "Artists").
///
/// <para>
/// Only users with <c>IsActive == true</c> and <c>IsDeleted == false</c> are included
/// because inactive staff cannot participate in rehearsals.
/// </para>
///
/// <para>Response shape:</para>
/// <code>
/// {
///   "Conductors":            [ { "id": "...", "fullName": "...", ... } ],
///   "Directors":             [ ... ],
///   "Artists / Vocalists":   [ ... ],
///   "Administrative Staff":  [ ... ]
/// }
/// </code>
/// </summary>
public record GetUsersGroupedByRoleQuery
    : IRequest<ApiResponse<Dictionary<string, List<UserDto>>>>;

public sealed class GetUsersGroupedByRoleQueryHandler
    : IRequestHandler<GetUsersGroupedByRoleQuery, ApiResponse<Dictionary<string, List<UserDto>>>>
{
    private readonly UserManager<AppUser> _userManager;
    private readonly IMapper              _mapper;

    public GetUsersGroupedByRoleQueryHandler(UserManager<AppUser> userManager, IMapper mapper)
    {
        _userManager = userManager;
        _mapper      = mapper;
    }

    public async Task<ApiResponse<Dictionary<string, List<UserDto>>>> Handle(
        GetUsersGroupedByRoleQuery query, CancellationToken ct)
    {
        // Fetch all active, non-deleted users in one database round-trip.
        var allUsers = await _userManager.Users
            .AsNoTracking()
            .Where(u => u.IsActive && !u.IsDeleted)
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .ToListAsync(ct);

        // Group by the domain UserRole enum and produce a dictionary whose
        // keys are human-readable plural group labels suitable for UI headings.
        var grouped = allUsers
            .GroupBy(u => u.Role)
            .OrderBy(g => (int)g.Key)
            .ToDictionary(
                keySelector:     g => ToGroupLabel(g.Key),
                elementSelector: g => _mapper.Map<List<UserDto>>(g.ToList()));

        return ApiResponse<Dictionary<string, List<UserDto>>>.Success(
            grouped,
            $"Users grouped by role returned successfully. " +
            $"Total active users: {allUsers.Count}.");
    }

    /// <summary>
    /// Converts a <see cref="UserRole"/> enum value into the display label
    /// used as the group heading in the front-end multi-select.
    /// </summary>
    private static string ToGroupLabel(UserRole role) => role switch
    {
        UserRole.Administrator => "Administrators",
        UserRole.Conductor     => "Conductors",
        UserRole.Director      => "Directors",
        UserRole.Artist        => "Artists / Vocalists",
        UserRole.Staff         => "Administrative Staff",
        _                      => role.ToString()
    };
}

// ═════════════════════════════════════════════════════════════════════════════
// GET USER BY ID
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>Returns a single user's admin profile by their Identity user ID.</summary>
public record GetUserByIdQuery(string UserId) : IRequest<ApiResponse<AdminUserDto>>;

public sealed class GetUserByIdQueryHandler
    : IRequestHandler<GetUserByIdQuery, ApiResponse<AdminUserDto>>
{
    private readonly UserManager<AppUser> _userManager;
    private readonly IMapper              _mapper;

    public GetUserByIdQueryHandler(UserManager<AppUser> userManager, IMapper mapper)
    {
        _userManager = userManager;
        _mapper      = mapper;
    }

    public async Task<ApiResponse<AdminUserDto>> Handle(
        GetUserByIdQuery query, CancellationToken ct)
    {
        var user = await _userManager.FindByIdAsync(query.UserId);

        if (user is null || user.IsDeleted)
            throw new TheatreERP.Domain.Exceptions.NotFoundException(
                nameof(AppUser), query.UserId);

        return ApiResponse<AdminUserDto>.Success(_mapper.Map<AdminUserDto>(user));
    }
}
