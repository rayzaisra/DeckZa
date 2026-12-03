using DeckZa.Application.DTOs.Audit;
using DeckZa.Application.DTOs.General;
using DeckZa.Application.DTOs.Tasks;

namespace DeckZa.Application.Interfaces.Queries;

public interface IUserAuditQueryService
{
    /// <summary>TASK3-006: daftar perubahan entitlement (Subscription Audit), paged + filter.</summary>
    Task<GeneralListResponseDto<UserAuditListItemDto>> GetListAsync(
        DataTableRequestDto request,
        string? user,
        DateTime? dateFrom,
        DateTime? dateTo,
        string? column,
        CancellationToken cancellationToken = default);
}
