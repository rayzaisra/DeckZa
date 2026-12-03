using DeckZa.Application.Interfaces;

namespace DeckZa.Api.Services;

/// <summary>
/// TASK3-005: job harian penegakan masa aktif. Menurunkan user (non-admin) yang
/// entitlement-nya lewat ke plan gratis; tidak menghapus data apa pun.
/// Idempoten: user yang sudah di Guest dilewati.
/// </summary>
public class SubscriptionExpiryJob
{
    private readonly IEntitlementEnforcementService _enforcementService;
    private readonly IErrorLogService _errorLog;
    private readonly ILogger<SubscriptionExpiryJob> _logger;

    public SubscriptionExpiryJob(
        IEntitlementEnforcementService enforcementService,
        IErrorLogService errorLog,
        ILogger<SubscriptionExpiryJob> logger)
    {
        _enforcementService = enforcementService;
        _errorLog = errorLog;
        _logger = logger;
    }

    public async Task ExpireAsync()
    {
        try
        {
            var count = await _enforcementService.ExpireOverdueAsync();
            _logger.LogInformation("Subscription expiry job completed. Downgraded users: {Count}", count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Subscription expiry job failed");
            await _errorLog.LogAsync("SubscriptionExpiry", "ERROR", ex, "system");
        }
    }
}
