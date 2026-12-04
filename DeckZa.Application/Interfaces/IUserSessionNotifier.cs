namespace DeckZa.Application.Interfaces;

public interface IUserSessionNotifier
{
    Task NotifySessionRevokedAsync(string userId, string? sessionId);

    /// <summary>TASK3-012: sesi berakhir karena idle (bedakan dari SessionRevoked).</summary>
    Task NotifySessionIdleExpiredAsync(string userId, string? sessionId);
}
