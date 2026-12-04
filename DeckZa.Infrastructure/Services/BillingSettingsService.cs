using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

using DeckZa.Application.Interfaces;
using DeckZa.Domain.Enums;
using DeckZa.Infrastructure.Data;

namespace DeckZa.Infrastructure.Services;

public class BillingSettingsService : IBillingSettingsService
{
    private const string CacheKey = "billing-mode";
    private const string LastSeenModeCacheKey = "billing-mode-last-seen";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan LastSeenDuration = TimeSpan.FromHours(24);

    private readonly DeckZaDbContext _context;
    private readonly IMemoryCache _cache;
    private readonly IEntitlementAuditLogger _entitlementAuditLogger;

    public BillingSettingsService(DeckZaDbContext context, IMemoryCache cache, IEntitlementAuditLogger entitlementAuditLogger)
    {
        _context = context;
        _cache = cache;
        _entitlementAuditLogger = entitlementAuditLogger;
    }

    public async Task<string> GetBillingModeAsync(CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(CacheKey, out string? cached) && !string.IsNullOrWhiteSpace(cached))
        {
            return cached;
        }

        var value = await _context.rf_default_value
            .AsNoTracking()
            .Where(e => e.def_code == "BILL_MODE" && e.isActive == true && e.isDeleted == false)
            .Select(e => e.def_value)
            .FirstOrDefaultAsync(cancellationToken);

        var mode = Normalize(value);

        // TASK3-006 (G2a): catat perubahan BILL_MODE saat pertama kali terbaca setelah berubah.
        var lastSeen = _cache.TryGetValue(LastSeenModeCacheKey, out string? seenMode) ? seenMode : null;
        if (lastSeen != null && !string.Equals(lastSeen, mode, StringComparison.Ordinal))
        {
            await _entitlementAuditLogger.LogAsync("system", string.Empty, "billing_mode", lastSeen, mode, cancellationToken);
        }

        _cache.Set(CacheKey, mode, CacheDuration);
        _cache.Set(LastSeenModeCacheKey, mode, LastSeenDuration);
        return mode;
    }

    public async Task<int> GetRenewalReminderDaysAsync(CancellationToken cancellationToken = default)
    {
        var value = await _context.rf_default_value
            .AsNoTracking()
            .Where(e => e.def_code == "BILL_RMDAY" && e.isActive == true && e.isDeleted == false)
            .Select(e => e.def_value)
            .FirstOrDefaultAsync(cancellationToken);

        // Fail-safe: nilai tidak valid → default 7; nilai ≤ 0 menonaktifkan reminder.
        return int.TryParse(value?.Trim(), out var days) ? days : 7;
    }

    public async Task<int> GetAbuseRegistrationIpLimitAsync(CancellationToken cancellationToken = default)
        => await GetAbuseIntAsync("ABUSE_RGIP", 3, cancellationToken);

    public async Task<int> GetAbuseQuotaHitsPerDayAsync(CancellationToken cancellationToken = default)
        => await GetAbuseIntAsync("ABUSE_QTDT", 10, cancellationToken);

    public async Task<int> GetActivityRetentionDaysAsync(CancellationToken cancellationToken = default)
        // def_code maksimal 10 karakter (konstrain rf_default_value): ABUSE_RETAIN_D → ABUSE_RTND.
        => await GetAbuseIntAsync("ABUSE_RTND", 90, cancellationToken);

    // TASK3-009: pembaca parameter ABUSE_* dengan fail-safe ke nilai default.
    private async Task<int> GetAbuseIntAsync(string defCode, int fallback, CancellationToken cancellationToken)
    {
        var value = await _context.rf_default_value
            .AsNoTracking()
            .Where(e => e.def_code == defCode && e.isActive == true && e.isDeleted == false)
            .Select(e => e.def_value)
            .FirstOrDefaultAsync(cancellationToken);

        return int.TryParse(value?.Trim(), out var result) ? result : fallback;
    }
    // Fail-safe
    // Fail-safe: nilai kosong atau tidak dikenal kembali ke ONE_TIME.
    private static string Normalize(string? value)
    {
        var normalized = value?.Trim().ToUpperInvariant();
        return normalized == Const.BillingMode.SUBSCRIPTION
            ? Const.BillingMode.SUBSCRIPTION
            : Const.BillingMode.ONE_TIME;
    }
}
