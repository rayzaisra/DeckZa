using Microsoft.EntityFrameworkCore;

using DeckZa.Application.Interfaces.Repositories;
using DeckZa.Domain.Entities;
using DeckZa.Domain.Enums;
using DeckZa.Infrastructure.Data;

namespace DeckZa.Infrastructure.Repositories.Auth;

public class UmUserAppRepository : IUmUserAppRepository
{
    private readonly DeckZaDbContext _context;

    public UmUserAppRepository(DeckZaDbContext context) => _context = context;

    public Task<um_user_app?> GetByIdAsync(string userId)
        => _context.um_user_app.FirstOrDefaultAsync(e => e.user_id == userId);

    public Task<um_user_app?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
        => _context.um_user_app.FirstOrDefaultAsync(
            e => e.email != null && e.email == email,
            cancellationToken);

    public Task<um_user_app?> GetByExternalProviderIdAsync(string provider, string providerId, CancellationToken cancellationToken = default)
        => _context.um_user_app.FirstOrDefaultAsync(
            e => e.external_provider == provider && e.external_provider_id == providerId,
            cancellationToken);

    public Task<um_user_app?> FindByIdOrEmailAsync(
        string identifier,
        CancellationToken cancellationToken = default)
        => _context.um_user_app.FirstOrDefaultAsync(
            e => e.user_id == identifier || (e.email != null && e.email == identifier),
            cancellationToken);

    public Task<um_user_app?> GetActiveByIdAsync(string userId, CancellationToken cancellationToken = default)
        => _context.um_user_app.FirstOrDefaultAsync(
            e => e.user_id == userId && e.isDeleted != true,
            cancellationToken);

    public Task<bool> ExistsAnyAsync(string userId, CancellationToken cancellationToken = default)
        => _context.um_user_app.AnyAsync(e => e.user_id == userId, cancellationToken);

    public Task<bool> ExistsActiveAsync(string userId, CancellationToken cancellationToken = default)
        => _context.um_user_app.AnyAsync(
            e => e.user_id == userId && e.isDeleted != true,
            cancellationToken);

    public Task AddAsync(um_user_app entity, CancellationToken cancellationToken = default)
        => _context.um_user_app.AddAsync(entity, cancellationToken).AsTask();

    public Task UpdateAsync(um_user_app entity)
    {
        _context.um_user_app.Update(entity);
        return Task.CompletedTask;
    }
}

public class UmUserGroupRepository : IUmUserGroupRepository
{
    private readonly DeckZaDbContext _context;

    public UmUserGroupRepository(DeckZaDbContext context) => _context = context;

    public Task<um_user_group?> GetByIdAsync(string userId)
        => _context.um_user_group.FirstOrDefaultAsync(e => e.user_id == userId);

    public Task<um_user_group?> GetActiveByIdAsync(string userId, CancellationToken cancellationToken = default)
        => _context.um_user_group.FirstOrDefaultAsync(
            e => e.user_id == userId && e.isDeleted != true,
            cancellationToken);

    public Task<bool> ExistsActiveByUserAsync(string userId, CancellationToken cancellationToken = default)
        => _context.um_user_group.AnyAsync(
            e => e.user_id == userId && e.isDeleted != true,
            cancellationToken);

    public Task<bool> ExistsActiveByGroupAsync(string groupId, CancellationToken cancellationToken = default)
        => _context.um_user_group.AnyAsync(
            e => e.group_id == groupId && e.isDeleted != true,
            cancellationToken);

    public Task<List<string>> GetActiveAdministratorUserIdsAsync(
        CancellationToken cancellationToken = default)
        => (from userGroup in _context.um_user_group
            join appUser in _context.um_user_app on userGroup.user_id equals appUser.user_id
            where userGroup.group_id == Const.DEFAULT_GROUP_ID_ADMINISTRATOR_CODE
                  && appUser.isActive == true
                  && appUser.isDeleted != true
            select userGroup.user_id)
            .Distinct()
            .ToListAsync(cancellationToken);

    public Task<string?> GetGroupNameAsync(string groupId)
        => _context.um_group_app
            .Where(e => e.group_id == groupId && e.isDeleted != true)
            .Select(e => e.group_name)
            .FirstOrDefaultAsync();

    public Task AddAsync(um_user_group entity, CancellationToken cancellationToken = default)
        => _context.um_user_group.AddAsync(entity, cancellationToken).AsTask();

    public Task UpdateAsync(um_user_group entity)
    {
        _context.um_user_group.Update(entity);
        return Task.CompletedTask;
    }
}

public class UmUserAppSessionRepository : IUmUserAppSessionRepository
{
    private readonly DeckZaDbContext _context;

    public UmUserAppSessionRepository(DeckZaDbContext context) => _context = context;

    public async Task UpsertAsync(string userId, string? sessionId)
    {
        var session = await _context.um_user_app_session.FirstOrDefaultAsync(e => e.user_id == userId);
        if (session == null)
        {
            _context.um_user_app_session.Add(new um_user_app_session
            {
                user_id = userId,
                session_id = sessionId,
                last_activity = DateTime.UtcNow,
            });
            return;
        }

        session.session_id = sessionId;
        session.last_activity = DateTime.UtcNow;
    }

    public async Task RemoveAsync(string userId)
    {
        var session = await _context.um_user_app_session.FirstOrDefaultAsync(e => e.user_id == userId);
        if (session != null)
        {
            _context.um_user_app_session.Remove(session);
        }
    }

    public async Task<um_user_app_session?> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default)
        => await _context.um_user_app_session.FirstOrDefaultAsync(e => e.user_id == userId, cancellationToken);

    /// <summary>TASK3-012: update kondisional — hanya bila session cocok dan last_activity lebih tua dari throttle.</summary>
    public async Task<bool> TouchActivityIfStaleAsync(
        string userId,
        string sessionId,
        TimeSpan throttle,
        DateTime nowUtc,
        CancellationToken ct = default)
    {
        var threshold = nowUtc - throttle;
        var updated = await _context.um_user_app_session
            .Where(e => e.user_id == userId
                        && e.session_id == sessionId
                        && (e.last_activity == null || e.last_activity <= threshold))
            .ExecuteUpdateAsync(
                setter => setter.SetProperty(e => e.last_activity, nowUtc),
                ct);
        return updated > 0;
    }
}

public class UmUserAppFlagRepository : IUmUserAppFlagRepository
{
    private readonly DeckZaDbContext _context;

    public UmUserAppFlagRepository(DeckZaDbContext context) => _context = context;

    public Task<um_user_app_flag?> GetByUserIdAsync(string userId)
        => _context.um_user_app_flag.FirstOrDefaultAsync(e => e.user_id == userId);

    public Task AddAsync(um_user_app_flag entity)
        => _context.um_user_app_flag.AddAsync(entity).AsTask();

    public Task UpdateAsync(um_user_app_flag entity)
    {
        _context.um_user_app_flag.Update(entity);
        return Task.CompletedTask;
    }

    public async Task<string?> RevokeSessionAsync(string userId, CancellationToken cancellationToken = default)
    {
        var flag = await _context.um_user_app_flag
            .FirstOrDefaultAsync(e => e.user_id == userId, cancellationToken);

        if (flag == null)
        {
            return null;
        }

        var revokedSessionId = flag.session_id;

        flag.session_id = null;
        flag.is_login = false;

        await _context.SaveChangesAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(revokedSessionId) ? null : revokedSessionId;
    }
}

public class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly DeckZaDbContext _context;

    public RefreshTokenRepository(DeckZaDbContext context) => _context = context;

    public Task<um_user_refresh_token?> GetByTokenHashAsync(string tokenHash)
        => _context.um_user_refresh_token
            .FirstOrDefaultAsync(e => e.refresh_token == tokenHash && !e.is_revoked);

    public Task AddAsync(um_user_refresh_token entity)
        => _context.um_user_refresh_token.AddAsync(entity).AsTask();

    public Task UpdateAsync(um_user_refresh_token entity)
    {
        _context.um_user_refresh_token.Update(entity);
        return Task.CompletedTask;
    }

    public async Task RevokeAllUserTokensAsync(string userId)
    {
        var tokens = await _context.um_user_refresh_token
            .Where(e => e.user_id == userId && !e.is_revoked)
            .ToListAsync();

        foreach (var token in tokens)
        {
            token.is_revoked = true;
            token.modifiedDate = DateTime.Now;
        }
    }
}
