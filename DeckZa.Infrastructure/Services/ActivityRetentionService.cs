using Microsoft.EntityFrameworkCore;

using DeckZa.Application.Interfaces;
using DeckZa.Infrastructure.Data;

namespace DeckZa.Infrastructure.Services;

public class ActivityRetentionService : IActivityRetentionService
{
    private readonly AuditLogDbContext _context;
    private readonly IBillingSettingsService _billingSettings;
    private readonly IErrorLogService _errorLog;

    public ActivityRetentionService(
        AuditLogDbContext context,
        IBillingSettingsService billingSettings,
        IErrorLogService errorLog)
    {
        _context = context;
        _billingSettings = billingSettings;
        _errorLog = errorLog;
    }

    public async Task<long> CleanupAsync(CancellationToken cancellationToken = default)
    {
        var retentionDays = await _billingSettings.GetActivityRetentionDaysAsync(cancellationToken);
        if (retentionDays <= 0)
        {
            // ABUSE_RETAIN_D ≤ 0: cleanup dinonaktifkan via parameter.
            return 0;
        }

        var cutoff = DateTime.Now.AddDays(-retentionDays);

        // TASK3-009 §0: bulk delete di luar jalur tracked entity — tabel log besar,
        // baris terhapus memang tidak dimaksudkan untuk masuk audit trail.
        var deleted = await _context.tb_log_activity
            .Where(e => e.created_date < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        return deleted;
    }
}
