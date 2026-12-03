using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

using DeckZa.Application.Interfaces;
using DeckZa.Domain.Enums;
using DeckZa.Infrastructure.Data;

namespace DeckZa.Infrastructure.Services;

public class BillingSettingsService : IBillingSettingsService
{
    private const string CacheKey = "billing-mode";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

    private readonly DeckZaDbContext _context;
    private readonly IMemoryCache _cache;

    public BillingSettingsService(DeckZaDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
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

        _cache.Set(CacheKey, mode, CacheDuration);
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
