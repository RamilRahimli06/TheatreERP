using AutoMapper;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using TheatreERP.Application.Common.Models;
using TheatreERP.Application.DTOs;
using TheatreERP.Domain.Entities;
using TheatreERP.Domain.Enums;
using TheatreERP.Domain.Exceptions;

namespace TheatreERP.Application.Features.Users.Commands;

// ═════════════════════════════════════════════════════════════════════════════
// CREATE USER  (Admin-only)
// ═════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Creates a new staff account. Only administrators may issue this command
/// (enforced at the controller level with <c>[Authorize(Roles = "Administrator")]</c>).
///
/// <para>Security invariants enforced by the handler:</para>
/// <list type="bullet">
///   <item><c>IsFirstLogin</c> is always set to <c>true</c> for every new account.
///         The field is never accepted from the caller; it is set server-side.</item>
///   <item>The provided password becomes the temporary credential the new user
///         must change on their first login.</item>
///   <item>No JWT is issued here – the user receives their credentials out-of-band
///         from the administrator and must log in and change their password.</item>
/// </list>
/// </summary>
public record CreateUserCommand(CreateUserRequest Request) : IRequest<ApiResponse<AdminUserDto>>;

public sealed class CreateUserCommandHandler
    : IRequestHandler<CreateUserCommand, ApiResponse<AdminUserDto>>
{
    private readonly UserManager<AppUser> _userManager;
    private readonly IMapper              _mapper;

    public CreateUserCommandHandler(UserManager<AppUser> userManager, IMapper mapper)
    {
        _userManager = userManager;
        _mapper      = mapper;
    }

    public async Task<ApiResponse<AdminUserDto>> Handle(
        CreateUserCommand command, CancellationToken ct)
    {
        var req = command.Request;

        // ── Guard: email uniqueness ────────────────────────────────────────────
        var existing = await _userManager.FindByEmailAsync(req.Email);
        if (existing is not null)
            throw new BusinessRuleException(
                $"An account with email '{req.Email}' already exists.");

        // ── Build new user, enforcing IsFirstLogin = true server-side ──────────
        var user = new AppUser
        {
            FirstName          = req.FirstName.Trim(),
            LastName           = req.LastName.Trim(),
            Email              = req.Email.Trim().ToLowerInvariant(),
            NormalizedEmail    = req.Email.Trim().ToUpperInvariant(),
            UserName           = req.Email.Trim().ToLowerInvariant(),
            NormalizedUserName = req.Email.Trim().ToUpperInvariant(),
            Role               = req.Role,
            Specialisation     = req.Specialisation?.Trim(),
            IsActive           = true,
            IsDeleted          = false,
            IsFirstLogin       = true,   // ALWAYS true for new accounts – never override
            EmailConfirmed     = true,   // Admin creates accounts; no email verification step
            CreatedAt          = DateTime.UtcNow
        };

        // ── Persist via Identity (hashes password with PBKDF2) ─────────────────
        var createResult = await _userManager.CreateAsync(user, req.Password);

        if (!createResult.Succeeded)
        {
            var errors = createResult.Errors
                .ToDictionary(e => e.Code, e => new[] { e.Description });
            throw new ValidationException(errors);
        }

        // ── Assign the matching ASP.NET Core Identity role ─────────────────────
        var roleResult = await _userManager.AddToRoleAsync(user, req.Role.ToString());

        if (!roleResult.Succeeded)
        {
            // The user was created; the role assignment failed.
            // Log a warning and continue – the account is usable but may lack
            // policy-based permissions until fixed by the administrator.
            // In a real production system you would roll back or raise an alert.
            var roleErrors = string.Join(", ",
                roleResult.Errors.Select(e => e.Description));

            throw new BusinessRuleException(
                $"User '{req.Email}' was created but role '{req.Role}' " +
                $"assignment failed: {roleErrors}. Please update the user's role manually.");
        }

        var dto = _mapper.Map<AdminUserDto>(user);
        return ApiResponse<AdminUserDto>.Success(
            dto,
            $"User '{user.FullName}' created successfully. " +
            $"They must change their password on first login.");
    }
}

public sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        RuleFor(x => x.Request.FirstName)
            .NotEmpty().WithMessage("First name is required.")
            .MaximumLength(100).WithMessage("First name must not exceed 100 characters.")
            .Matches(@"^[\p{L}\s\-']+$")
            .WithMessage("First name may only contain letters, spaces, hyphens, and apostrophes.");

        RuleFor(x => x.Request.LastName)
            .NotEmpty().WithMessage("Last name is required.")
            .MaximumLength(100).WithMessage("Last name must not exceed 100 characters.")
            .Matches(@"^[\p{L}\s\-']+$")
            .WithMessage("Last name may only contain letters, spaces, hyphens, and apostrophes.");

        RuleFor(x => x.Request.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Email format is invalid.")
            .MaximumLength(256).WithMessage("Email must not exceed 256 characters.");

        RuleFor(x => x.Request.Password)
            .NotEmpty().WithMessage("A temporary password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.")
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.")
            .Matches("[^a-zA-Z0-9]")
            .WithMessage("Password must contain at least one special character.");

        RuleFor(x => x.Request.Role)
            .IsInEnum().WithMessage("The specified role is not valid.")
            .Must(r => r != UserRole.Administrator)
            .WithMessage("Creating Administrator accounts via the API is not permitted. " +
                         "Use the database seeder or a dedicated setup tool.");

        RuleFor(x => x.Request.Specialisation)
            .MaximumLength(200).WithMessage("Specialisation must not exceed 200 characters.")
            .When(x => x.Request.Specialisation is not null);
    }
}
