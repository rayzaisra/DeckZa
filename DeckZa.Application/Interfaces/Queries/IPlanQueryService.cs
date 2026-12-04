using DeckZa.Application.DTOs.Plans;

namespace DeckZa.Application.Interfaces.Queries;

public interface IPlanQueryService
{
    Task<List<PlanDto>> GetActivePlansAsync(CancellationToken cancellationToken = default);
    Task<List<OwnedPlanDto>> GetOwnedPlansAsync(string userId, CancellationToken cancellationToken = default);
}
