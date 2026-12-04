using DeckZa.Domain.Entities;

namespace DeckZa.Application.Interfaces.Repositories;

public interface IUmUserAppSessionRepository
{
    Task UpsertAsync(string userId, string? sessionId);
    Task RemoveAsync(string userId);
    /// <summary>TASK3-012: ambil baris sesi user.</summary>
    Task<um_user_app_session?> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// TASK3-012: update last_activity hanya bila melewati throttle window —
    /// aman konkurensi (update kondisional, tidak write per request).
    /// </summary>
    Task<bool> TouchActivityIfStaleAsync(string userId, string sessionId, TimeSpan throttle, DateTime nowUtc, CancellationToken ct = default);
}
