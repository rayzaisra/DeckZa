using DeckZa.Application.Interfaces;

namespace DeckZa.Api.Services;

/// <summary>
/// TASK3-005: job harian pengingat perpanjangan (BILL_RMDAY hari sebelum expiry).
/// Idempoten per entitlement per hari via tb_user_entitlement.reminder_sent_date.
/// </summary>
public class SubscriptionReminderJob
{
    private readonly IEntitlementEnforcementService _enforcementService;
    private readonly IErrorLogService _errorLog;
    private readonly ILogger<SubscriptionReminderJob> _logger;

    public SubscriptionReminderJob(
        IEntitlementEnforcementService enforcementService,
        IErrorLogService errorLog,
        ILogger<SubscriptionReminderJob> logger)
    {
        _enforcementService = enforcementService;
        _errorLog = errorLog;
        _logger = logger;
    }

    public async Task RemindAsync()
    {
        try
        {
            var count = await _enforcementService.SendRemindersAsync();
            _logger.LogInformation("Subscription reminder job completed. Reminders sent: {Count}", count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Subscription reminder job failed");
            await _errorLog.LogAsync("SubscriptionReminder", "ERROR", ex, "system");
        }
    }
}
