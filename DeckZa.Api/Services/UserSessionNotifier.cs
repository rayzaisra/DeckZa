using Microsoft.AspNetCore.SignalR;

using DeckZa.Api.Hubs;
using DeckZa.Application.Interfaces;

namespace DeckZa.Api.Services;

public class UserSessionNotifier : IUserSessionNotifier
{
    private readonly IHubContext<UserHub> _hub;

    public UserSessionNotifier(IHubContext<UserHub> hub) => _hub = hub;

    public Task NotifySessionRevokedAsync(string userId, string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return Task.CompletedTask;
        }

        return _hub.Clients
            .Group($"{userId}:{sessionId}")
            .SendAsync("SessionRevoked", "This account signed in from another browser.");
    }

    /// <summary>TASK3-012: event khusus idle timeout — klien menampilkan pesan berbeda dari SessionRevoked.</summary>
    public Task NotifySessionIdleExpiredAsync(string userId, string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return Task.CompletedTask;
        }

        return _hub.Clients
            .Group($"{userId}:{sessionId}")
            .SendAsync("SessionIdleExpired", "Your session ended due to inactivity.");
    }
}
