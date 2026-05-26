using AutoMapper;
using FluentValidation;
using MediatR;
using TheatreERP.Application.Common.Interfaces;
using TheatreERP.Application.Common.Models;
using TheatreERP.Application.DTOs;
using TheatreERP.Domain.Entities;
using TheatreERP.Domain.Exceptions;
using TheatreERP.Domain.Interfaces;

namespace TheatreERP.Application.Features.Rooms.Commands
{

    // =====================================================================
    // ROOM COMMANDS
    // =====================================================================

    public record CreateRoomCommand(CreateRoomRequest Request) : IRequest<ApiResponse<RoomDto>>;

    public sealed class CreateRoomCommandHandler : IRequestHandler<CreateRoomCommand, ApiResponse<RoomDto>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;
        private readonly ICurrentUser _currentUser;

        public CreateRoomCommandHandler(IUnitOfWork unitOfWork, IMapper mapper, ICurrentUser currentUser)
        {
            _unitOfWork = unitOfWork;
            _mapper = mapper;
            _currentUser = currentUser;
        }

        public async Task<ApiResponse<RoomDto>> Handle(CreateRoomCommand command, CancellationToken ct)
        {
            var room = _mapper.Map<Room>(command.Request);
            room.CreatedBy = _currentUser.UserId;

            await _unitOfWork.Rooms.AddAsync(room, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return ApiResponse<RoomDto>.Success(_mapper.Map<RoomDto>(room), "Room created successfully.");
        }
    }

    public sealed class CreateRoomCommandValidator : AbstractValidator<CreateRoomCommand>
    {
        public CreateRoomCommandValidator()
        {
            RuleFor(x => x.Request.Name)
                .NotEmpty().WithMessage("Room name is required.")
                .MaximumLength(200).WithMessage("Room name must not exceed 200 characters.");

            RuleFor(x => x.Request.Capacity)
                .GreaterThan(0).WithMessage("Capacity must be greater than zero.")
                .LessThanOrEqualTo(5000).WithMessage("Capacity cannot exceed 5000.");
        }
    }

    public record UpdateRoomCommand(UpdateRoomRequest Request) : IRequest<ApiResponse<RoomDto>>;

    public sealed class UpdateRoomCommandHandler : IRequestHandler<UpdateRoomCommand, ApiResponse<RoomDto>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;
        private readonly ICurrentUser _currentUser;

        public UpdateRoomCommandHandler(IUnitOfWork unitOfWork, IMapper mapper, ICurrentUser currentUser)
        {
            _unitOfWork = unitOfWork;
            _mapper = mapper;
            _currentUser = currentUser;
        }

        public async Task<ApiResponse<RoomDto>> Handle(UpdateRoomCommand command, CancellationToken ct)
        {
            var room = await _unitOfWork.Rooms.GetByIdAsync(command.Request.Id, ct)
                ?? throw new NotFoundException(nameof(Room), command.Request.Id);

            _mapper.Map(command.Request, room);
            room.UpdatedAt = DateTime.UtcNow;
            room.UpdatedBy = _currentUser.UserId;

            await _unitOfWork.Rooms.UpdateAsync(room, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return ApiResponse<RoomDto>.Success(_mapper.Map<RoomDto>(room), "Room updated successfully.");
        }
    }

    public record DeleteRoomCommand(Guid RoomId) : IRequest<ApiResponse>;

    public sealed class DeleteRoomCommandHandler : IRequestHandler<DeleteRoomCommand, ApiResponse>
    {
        private readonly IUnitOfWork _unitOfWork;

        public DeleteRoomCommandHandler(IUnitOfWork unitOfWork) => _unitOfWork = unitOfWork;

        public async Task<ApiResponse> Handle(DeleteRoomCommand command, CancellationToken ct)
        {
            if (!await _unitOfWork.Rooms.ExistsAsync(r => r.Id == command.RoomId, ct))
                throw new NotFoundException(nameof(Room), command.RoomId);

            await _unitOfWork.Rooms.SoftDeleteAsync(command.RoomId, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return ApiResponse.Success("Room deleted successfully.");
        }
    }



    public record GetRoomsQuery(PaginationRequest Pagination) : IRequest<ApiResponse<PagedResponse<RoomDto>>>;

    public sealed class GetRoomsQueryHandler
        : IRequestHandler<GetRoomsQuery, ApiResponse<PagedResponse<RoomDto>>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public GetRoomsQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
        {
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<ApiResponse<PagedResponse<RoomDto>>> Handle(
            GetRoomsQuery query, CancellationToken ct)
        {
            var (items, total) = await _unitOfWork.Rooms.GetPagedAsync(
                query.Pagination.PageNumber, query.Pagination.PageSize, null, ct);

            return ApiResponse<PagedResponse<RoomDto>>.Success(new PagedResponse<RoomDto>
            {
                Items = _mapper.Map<IReadOnlyList<RoomDto>>(items),
                TotalCount = total,
                PageNumber = query.Pagination.PageNumber,
                PageSize = query.Pagination.PageSize
            });
        }
    }

    public record GetRoomByIdQuery(Guid RoomId) : IRequest<ApiResponse<RoomDto>>;

    public sealed class GetRoomByIdQueryHandler : IRequestHandler<GetRoomByIdQuery, ApiResponse<RoomDto>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public GetRoomByIdQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
        {
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<ApiResponse<RoomDto>> Handle(GetRoomByIdQuery query, CancellationToken ct)
        {
            var room = await _unitOfWork.Rooms.GetByIdAsync(query.RoomId, ct)
                ?? throw new NotFoundException(nameof(Room), query.RoomId);

            return ApiResponse<RoomDto>.Success(_mapper.Map<RoomDto>(room));
        }
    }

    public record GetAvailableRoomsQuery(DateRangeRequest DateRange)
        : IRequest<ApiResponse<IEnumerable<RoomDto>>>;

    public sealed class GetAvailableRoomsQueryHandler
        : IRequestHandler<GetAvailableRoomsQuery, ApiResponse<IEnumerable<RoomDto>>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public GetAvailableRoomsQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
        {
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<ApiResponse<IEnumerable<RoomDto>>> Handle(
            GetAvailableRoomsQuery query, CancellationToken ct)
        {
            var rooms = await _unitOfWork.Rooms.GetAvailableRoomsAsync(
                query.DateRange.Start, query.DateRange.End, ct);

            return ApiResponse<IEnumerable<RoomDto>>.Success(_mapper.Map<IEnumerable<RoomDto>>(rooms));
        }
    }

    // =====================================================================
    // REPERTOIRE COMMANDS + QUERIES
    // =====================================================================



    public record CreateRepertoireCommand(CreateRepertoireRequest Request)
        : IRequest<ApiResponse<RepertoireDto>>;

    public sealed class CreateRepertoireCommandHandler
        : IRequestHandler<CreateRepertoireCommand, ApiResponse<RepertoireDto>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;
        private readonly ICurrentUser _currentUser;

        public CreateRepertoireCommandHandler(
            IUnitOfWork unitOfWork, IMapper mapper, ICurrentUser currentUser)
        {
            _unitOfWork = unitOfWork;
            _mapper = mapper;
            _currentUser = currentUser;
        }

        public async Task<ApiResponse<RepertoireDto>> Handle(
            CreateRepertoireCommand command, CancellationToken ct)
        {
            var repertoire = _mapper.Map<Repertoire>(command.Request);
            repertoire.CreatedBy = _currentUser.UserId;

            await _unitOfWork.Repertoires.AddAsync(repertoire, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return ApiResponse<RepertoireDto>.Success(
                _mapper.Map<RepertoireDto>(repertoire), "Repertoire created successfully.");
        }
    }

    public sealed class CreateRepertoireCommandValidator : AbstractValidator<CreateRepertoireCommand>
    {
        public CreateRepertoireCommandValidator()
        {
            RuleFor(x => x.Request.Title)
                .NotEmpty().WithMessage("Title is required.")
                .MaximumLength(300).WithMessage("Title must not exceed 300 characters.");

            RuleFor(x => x.Request.Genre)
                .NotEmpty().WithMessage("Genre is required.")
                .MaximumLength(100);

            RuleFor(x => x.Request.ActCount)
                .GreaterThan(0).WithMessage("Act count must be greater than zero.");

            RuleFor(x => x.Request.ApproximateDurationMinutes)
                .GreaterThan(0).WithMessage("Duration must be greater than zero.");
        }
    }



    public record GetRepertoiresQuery(PaginationRequest Pagination)
        : IRequest<ApiResponse<PagedResponse<RepertoireDto>>>;

    public sealed class GetRepertoiresQueryHandler
        : IRequestHandler<GetRepertoiresQuery, ApiResponse<PagedResponse<RepertoireDto>>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public GetRepertoiresQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
        {
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<ApiResponse<PagedResponse<RepertoireDto>>> Handle(
            GetRepertoiresQuery query, CancellationToken ct)
        {
            var (items, total) = await _unitOfWork.Repertoires.GetPagedAsync(
                query.Pagination.PageNumber, query.Pagination.PageSize, null, ct);

            return ApiResponse<PagedResponse<RepertoireDto>>.Success(new PagedResponse<RepertoireDto>
            {
                Items = _mapper.Map<IReadOnlyList<RepertoireDto>>(items),
                TotalCount = total,
                PageNumber = query.Pagination.PageNumber,
                PageSize = query.Pagination.PageSize
            });
        }
    }

    public record GetRepertoireByIdQuery(Guid RepertoireId) : IRequest<ApiResponse<RepertoireDto>>;

    public sealed class GetRepertoireByIdQueryHandler
        : IRequestHandler<GetRepertoireByIdQuery, ApiResponse<RepertoireDto>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public GetRepertoireByIdQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
        {
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<ApiResponse<RepertoireDto>> Handle(
            GetRepertoireByIdQuery query, CancellationToken ct)
        {
            var repertoire = await _unitOfWork.Repertoires.GetByIdAsync(query.RepertoireId, ct)
                ?? throw new NotFoundException(nameof(Repertoire), query.RepertoireId);

            return ApiResponse<RepertoireDto>.Success(_mapper.Map<RepertoireDto>(repertoire));
        }
    }
}
