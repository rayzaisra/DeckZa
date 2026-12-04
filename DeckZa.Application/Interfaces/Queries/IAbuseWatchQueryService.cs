using DeckZa.Application.DTOs.Audit;

namespace DeckZa.Application.Interfaces.Queries;

public interface IAbuseWatchQueryService
{
    /// <summary>TASK3-009 §2: ringkasan Abuse Watch (read-only, deteksi bukan pencegahan).</summary>
    Task<AbuseWatchSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
}
