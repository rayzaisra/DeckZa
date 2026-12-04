using DeckZa.Application.DTOs.General;
using DeckZa.Application.DTOs.Plans;

namespace DeckZa.Shared.Services;

public class PlanApiService
{
    private readonly ApiService _api;

    public PlanApiService(ApiService api)
    {
        _api = api;
    }

    public async Task<List<PlanDto>> GetPlansAsync()
        => await _api.GetFromJsonAsync<List<PlanDto>>("api/plan/list", unwrap: true)
           ?? new List<PlanDto>();

    public Task<EffectivePlanDto?> GetMyPlanAsync()
        => _api.GetFromJsonAsync<EffectivePlanDto>("api/plan/me", unwrap: true);

    // TASK3-004: pindah plan - mengembalikan envelope lengkap (pesan ber-key + plan efektif baru).
    public Task<ApiResponse<EffectivePlanDto>?> SelectAsync(string planId, CancellationToken cancellationToken = default)
        => _api.PostRawFromJsonAsync<PlanSelectRequestDto, ApiResponse<EffectivePlanDto>>(
            "api/plan/select",
            new PlanSelectRequestDto { PlanId = planId },
            cancellationToken);

    // TASK3-004: daftar plan milik user + status plan (15/16/17).
    public Task<List<OwnedPlanDto>?> GetOwnedAsync(CancellationToken cancellationToken = default)
        => _api.GetFromJsonAsync<List<OwnedPlanDto>>("api/plan/owned", unwrap: true, cancellationToken);
}
