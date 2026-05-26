using AutoMapper;
using TheatreERP.Application.DTOs;
using TheatreERP.Domain.Entities;

namespace TheatreERP.Application.Common.Mappings;

/// <summary>
/// AutoMapper profile that defines all entity → DTO projection rules.
/// Register via <c>services.AddAutoMapper(typeof(MappingProfile).Assembly)</c>.
/// </summary>
public sealed class MappingProfile : Profile
{
    public MappingProfile()
    {
        // ── AppUser → UserDto (public-facing, used inside TokenResponse etc.) ──
        CreateMap<AppUser, UserDto>()
            .ForMember(d => d.FullName,  o => o.MapFrom(s => s.FullName))
            .ForMember(d => d.RoleName,  o => o.MapFrom(s => s.Role.ToString()));

        // ── AppUser → AdminUserDto (admin panel; includes IsFirstLogin) ─────────
        CreateMap<AppUser, AdminUserDto>()
            .ForMember(d => d.FullName,     o => o.MapFrom(s => s.FullName))
            .ForMember(d => d.RoleName,     o => o.MapFrom(s => s.Role.ToString()))
            .ForMember(d => d.Email,        o => o.MapFrom(s => s.Email ?? string.Empty))
            .ForMember(d => d.IsFirstLogin, o => o.MapFrom(s => s.IsFirstLogin));

        // ── Room ─────────────────────────────────────────────────────────────────
        CreateMap<Room, RoomDto>();
        CreateMap<CreateRoomRequest, Room>();
        CreateMap<UpdateRoomRequest, Room>()
            .ForMember(d => d.Id,        o => o.Ignore())
            .ForMember(d => d.CreatedAt, o => o.Ignore())
            .ForMember(d => d.CreatedBy, o => o.Ignore());

        // ── Repertoire ───────────────────────────────────────────────────────────
        CreateMap<Repertoire, RepertoireDto>()
            .ForMember(d => d.Roles, o => o.MapFrom(s => s.Roles));

        CreateMap<CreateRepertoireRequest, Repertoire>();

        // ── RepertoireRole ───────────────────────────────────────────────────────
        CreateMap<RepertoireRole, RepertoireRoleDto>();
        CreateMap<CreateRepertoireRoleRequest, RepertoireRole>();

        // ── Rehearsal (summary – list views, calendar feeds) ─────────────────────
        CreateMap<Rehearsal, RehearsalSummaryDto>()
            .ForMember(d => d.StatusName,
                o => o.MapFrom(s => s.Status.ToString()))
            .ForMember(d => d.RoomName,
                o => o.MapFrom(s => s.Room != null ? s.Room.Name : string.Empty))
            .ForMember(d => d.RepertoireTitle,
                o => o.MapFrom(s => s.Repertoire != null ? s.Repertoire.Title : string.Empty))
            .ForMember(d => d.ConductorName,
                o => o.MapFrom(s => s.Conductor != null ? s.Conductor.FullName : string.Empty));

        // ── Rehearsal (full detail) ───────────────────────────────────────────────
        CreateMap<Rehearsal, RehearsalDto>()
            .ForMember(d => d.StatusName,
                o => o.MapFrom(s => s.Status.ToString()))
            .ForMember(d => d.DurationHours,
                o => o.MapFrom(s => s.DurationHours))
            .ForMember(d => d.Room,
                o => o.MapFrom(s => s.Room))
            .ForMember(d => d.Repertoire,
                o => o.MapFrom(s => s.Repertoire))
            .ForMember(d => d.Conductor,
                o => o.MapFrom(s => s.Conductor))
            .ForMember(d => d.Participants,
                o => o.MapFrom(s => s.Participants));

        // ── RehearsalParticipant ──────────────────────────────────────────────────
        CreateMap<RehearsalParticipant, ParticipantDto>()
            .ForMember(d => d.FullName,
                o => o.MapFrom(s => s.User != null ? s.User.FullName : string.Empty))
            .ForMember(d => d.Specialisation,
                o => o.MapFrom(s => s.User != null ? s.User.Specialisation : null))
            .ForMember(d => d.RoleName,
                o => o.MapFrom(s => s.RepertoireRole != null ? s.RepertoireRole.RoleName : null));
    }
}
