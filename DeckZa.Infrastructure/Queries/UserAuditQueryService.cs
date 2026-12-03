using Microsoft.EntityFrameworkCore;

using DeckZa.Application.DTOs.Audit;
using DeckZa.Application.DTOs.General;
using DeckZa.Application.Interfaces.Queries;
using DeckZa.Infrastructure.Data;

namespace DeckZa.Infrastructure.Queries;

public class UserAuditQueryService : IUserAuditQueryService
{
    private readonly DeckZaDbContext _context;

    public UserAuditQueryService(DeckZaDbContext context) => _context = context;

    public async Task<GeneralListResponseDto<UserAuditListItemDto>> GetListAsync(
        DataTableRequestDto request,
        string? user,
        DateTime? dateFrom,
        DateTime? dateTo,
        string? column,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, request.PageNumber);
        var pageSize = request.PageSize <= 0 ? 10 : Math.Min(request.PageSize, 200);

        var query = from detail in _context.um_user_audit_trail_detail.AsNoTracking()
                    join trail in _context.um_user_audit_trail.AsNoTracking()
                        on detail.um_user_audit_trail_id equals trail.id
                    select new UserAuditListItemDto
                    {
                        CreatedDate = trail.created_date,
                        Actor = trail.created_by,
                        TargetUserId = trail.target_user_id,
                        ColumnName = detail.column_name,
                        ValueBefore = detail.value_before,
                        Value = detail.value,
                    };

        if (!string.IsNullOrWhiteSpace(user))
        {
            query = query.Where(x =>
                (x.TargetUserId ?? string.Empty).Contains(user)
                || (x.Actor ?? string.Empty).Contains(user));
        }

        if (dateFrom.HasValue)
        {
            query = query.Where(x => x.CreatedDate >= dateFrom.Value);
        }

        if (dateTo.HasValue)
        {
            query = query.Where(x => x.CreatedDate < dateTo.Value.Date.AddDays(1));
        }

        if (!string.IsNullOrWhiteSpace(column))
        {
            query = query.Where(x => x.ColumnName == column);
        }

        var desc = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        query = (request.SortColumn ?? string.Empty).ToLowerInvariant() switch
        {
            "actor" => desc ? query.OrderByDescending(x => x.Actor) : query.OrderBy(x => x.Actor),
            "targetuser" => desc ? query.OrderByDescending(x => x.TargetUserId) : query.OrderBy(x => x.TargetUserId),
            "column" => desc ? query.OrderByDescending(x => x.ColumnName) : query.OrderBy(x => x.ColumnName),
            _ => desc ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var data = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        return new GeneralListResponseDto<UserAuditListItemDto> { Data = data, TotalCount = totalCount };
    }
}
