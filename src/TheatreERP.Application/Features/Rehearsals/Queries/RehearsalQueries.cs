using System.Linq.Expressions;
using AutoMapper;
using MediatR;
using TheatreERP.Application.Common.Models;
using TheatreERP.Application.DTOs;
using TheatreERP.Domain.Entities;
using TheatreERP.Domain.Exceptions;
using TheatreERP.Domain.Interfaces;

namespace TheatreERP.Application.Features.Rehearsals.Queries;

// =====================================================================
// GET PAGED LIST
// =====================================================================

/// <summary>Returns a paginated list of rehearsal summaries, with optional title search.</summary>
public record GetRehearsalsQuery(PaginationRequest Pagination, TheatreERP.Domain.Enums.RehearsalStatus? Status = null, string? ConductorId = null)
    : IRequest<ApiResponse<PagedResponse<RehearsalSummaryDto>>>;

public sealed class GetRehearsalsQueryHandler
    : IRequestHandler<GetRehearsalsQuery, ApiResponse<PagedResponse<RehearsalSummaryDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public GetRehearsalsQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<ApiResponse<PagedResponse<RehearsalSummaryDto>>> Handle(
        GetRehearsalsQuery query, CancellationToken ct)
    {
        var search = query.Pagination.Search?.Trim();

        Expression<Func<Rehearsal, bool>>? predicate = null;

        if (!string.IsNullOrEmpty(search) || query.Status.HasValue || !string.IsNullOrEmpty(query.ConductorId))
        {
            predicate = r =>
                (string.IsNullOrEmpty(search) || r.Title.Contains(search) || r.Repertoire.Title.Contains(search))
                && (!query.Status.HasValue || r.Status == query.Status.Value)
                && (string.IsNullOrEmpty(query.ConductorId) || r.ConductorId == query.ConductorId);
        }

        var paged = await _unitOfWork.Rehearsals.GetPagedAsync(
            query.Pagination.PageNumber,
            query.Pagination.PageSize,
            predicate,
            ct);

        var items = paged.Items;
        var total = paged.TotalCount;

        var response = new PagedResponse<RehearsalSummaryDto>
        {
            Items = _mapper.Map<IReadOnlyList<RehearsalSummaryDto>>(items),
            TotalCount = total,
            PageNumber = query.Pagination.PageNumber,
            PageSize = query.Pagination.PageSize
        };

        return ApiResponse<PagedResponse<RehearsalSummaryDto>>.Success(response);
    }
}

// =====================================================================
// GET MY REHEARSALS
// =====================================================================

public record GetMyRehearsalsQuery(string UserId)
    : IRequest<ApiResponse<IEnumerable<RehearsalSummaryDto>>>;

public sealed class GetMyRehearsalsQueryHandler
    : IRequestHandler<GetMyRehearsalsQuery, ApiResponse<IEnumerable<RehearsalSummaryDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public GetMyRehearsalsQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<ApiResponse<IEnumerable<RehearsalSummaryDto>>> Handle(
        GetMyRehearsalsQuery query, CancellationToken ct)
    {
        var byParticipant = await _unitOfWork.Rehearsals.GetByParticipantAsync(query.UserId, ct);
        var byConductor = await _unitOfWork.Rehearsals.GetByConductorAsync(query.UserId, ct);

        var combined = byParticipant.Concat(byConductor)
            .GroupBy(r => r.Id)
            .Select(g => g.First())
            .ToList();

        return ApiResponse<IEnumerable<RehearsalSummaryDto>>.Success(
            _mapper.Map<IEnumerable<RehearsalSummaryDto>>(combined));
    }
}

// =====================================================================
// GET BY ID
// =====================================================================

/// <summary>Returns full rehearsal detail including participants.</summary>
public record GetRehearsalByIdQuery(Guid RehearsalId) : IRequest<ApiResponse<RehearsalDto>>;

public sealed class GetRehearsalByIdQueryHandler
    : IRequestHandler<GetRehearsalByIdQuery, ApiResponse<RehearsalDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public GetRehearsalByIdQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<ApiResponse<RehearsalDto>> Handle(
        GetRehearsalByIdQuery query, CancellationToken ct)
    {
        var rehearsal = await _unitOfWork.Rehearsals.GetWithParticipantsAsync(query.RehearsalId, ct)
            ?? throw new NotFoundException(nameof(Rehearsal), query.RehearsalId);

        return ApiResponse<RehearsalDto>.Success(_mapper.Map<RehearsalDto>(rehearsal));
    }
}

// =====================================================================
// GET BY DATE RANGE (calendar / schedule feed)
// =====================================================================

/// <summary>Returns all rehearsals within a date range for calendar rendering.</summary>
public record GetRehearsalsByDateRangeQuery(DateRangeRequest DateRange)
    : IRequest<ApiResponse<IEnumerable<RehearsalSummaryDto>>>;

public sealed class GetRehearsalsByDateRangeQueryHandler
    : IRequestHandler<GetRehearsalsByDateRangeQuery, ApiResponse<IEnumerable<RehearsalSummaryDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public GetRehearsalsByDateRangeQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<ApiResponse<IEnumerable<RehearsalSummaryDto>>> Handle(
        GetRehearsalsByDateRangeQuery query, CancellationToken ct)
    {
        var rehearsals = await _unitOfWork.Rehearsals.GetByDateRangeAsync(
            query.DateRange.Start, query.DateRange.End, ct);

        return ApiResponse<IEnumerable<RehearsalSummaryDto>>.Success(
            _mapper.Map<IEnumerable<RehearsalSummaryDto>>(rehearsals));
    }
}

// =====================================================================
// GET BY CONDUCTOR
// =====================================================================

/// <summary>Returns all rehearsals assigned to a specific conductor.</summary>
public record GetRehearsalsByConductorQuery(string ConductorId)
    : IRequest<ApiResponse<IEnumerable<RehearsalSummaryDto>>>;

public sealed class GetRehearsalsByConductorQueryHandler
    : IRequestHandler<GetRehearsalsByConductorQuery, ApiResponse<IEnumerable<RehearsalSummaryDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public GetRehearsalsByConductorQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<ApiResponse<IEnumerable<RehearsalSummaryDto>>> Handle(
        GetRehearsalsByConductorQuery query, CancellationToken ct)
    {
        var rehearsals = await _unitOfWork.Rehearsals.GetByConductorAsync(query.ConductorId, ct);
        return ApiResponse<IEnumerable<RehearsalSummaryDto>>.Success(
            _mapper.Map<IEnumerable<RehearsalSummaryDto>>(rehearsals));
    }
}

