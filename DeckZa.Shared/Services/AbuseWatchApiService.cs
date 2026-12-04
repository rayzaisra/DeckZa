using System.Net.Http.Json;

using DeckZa.Application.DTOs.Audit;
using DeckZa.Application.DTOs.General;

namespace DeckZa.Shared.Services;

/// <summary>TASK3-009: klien halaman Abuse Watch.</summary>
public class AbuseWatchApiService
{
    private readonly ApiService _api;

    public AbuseWatchApiService(ApiService api) => _api = api;

    public Task<AbuseWatchSummaryDto?> GetSummaryAsync(CancellationToken cancellationToken = default)
        => _api.GetFromJsonAsync<AbuseWatchSummaryDto>("api/abuse-watch/summary", unwrap: true, cancellationToken);
}
