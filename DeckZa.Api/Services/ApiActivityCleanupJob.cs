using DeckZa.Application.Interfaces;

namespace DeckZa.Api.Services;

/// <summary>
/// TASK3-009 §0: job harian retensi tb_log_activity — menghapus baris lebih tua
/// dari ABUSE_RETAIN_D hari (default 90) agar Abuse Watch tidak melakukan full scan
/// pada tabel yang tumbuh tanpa batas.
/// </summary>
public class ApiActivityCleanupJob
{
    private readonly IActivityRetentionService _retentionService;
    private readonly IErrorLogService _errorLog;
    private readonly ILogger<ApiActivityCleanupJob> _logger;

    public ApiActivityCleanupJob(
        IActivityRetentionService retentionService,
        IErrorLogService errorLog,
        ILogger<ApiActivityCleanupJob> logger)
    {
        _retentionService = retentionService;
        _errorLog = errorLog;
        _logger = logger;
    }

    public async Task CleanupAsync()
    {
        try
        {
            var deleted = await _retentionService.CleanupAsync();
            _logger.LogInformation("Api activity cleanup job completed. Deleted rows: {Count}", deleted);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Api activity cleanup job failed");
            await _errorLog.LogAsync("ApiActivityCleanup", "ERROR", ex, "system");
        }
    }
}
