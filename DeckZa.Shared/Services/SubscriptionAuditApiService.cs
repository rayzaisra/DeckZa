using System.Net.Http.Json;

using DeckZa.Application.DTOs.Audit;
using DeckZa.Application.DTOs.General;
using DeckZa.Application.DTOs.Tasks;

namespace DeckZa.Shared.Services;

/// <summary>TASK3-006: klien halaman Subscription Audit.</summary>
public class SubscriptionAuditApiService
{
    private readonly ApiService _api;

    public SubscriptionAuditApiService(ApiService api) => _api = api;

    public async Task<PaginatedResponse<UserAuditListItemDto>> GetListAsync(
        DataTableRequestDto request,
        string? user,
        DateTime? dateFrom,
        DateTime? dateTo,
        string? column,
        CancellationToken cancellationToken = default)
    {
        var url = "api/audit/subscription/list"
                  + $"?user={Uri.EscapeDataString(user ?? string.Empty)}"
                  + $"&dateFrom={(dateFrom.HasValue ? Uri.EscapeDataString(dateFrom.Value.ToString("s")) : string.Empty)}"
                  + $"&dateTo={(dateTo.HasValue ? Uri.EscapeDataString(dateTo.Value.ToString("s")) : string.Empty)}"
                  + $"&column={Uri.EscapeDataString(column ?? string.Empty)}";

        return await _api.PostRawFromJsonAsync<DataTableRequestDto, PaginatedResponse<UserAuditListItemDto>>(
                   url,
                   request,
                   cancellationToken)
               ?? new PaginatedResponse<UserAuditListItemDto>();
    }
}
