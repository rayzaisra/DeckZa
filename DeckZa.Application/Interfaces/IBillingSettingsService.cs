namespace DeckZa.Application.Interfaces;

public interface IBillingSettingsService
{
    Task<string> GetBillingModeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Jumlah hari pengingat perpanjangan (BILL_RMDAY). Nilai tidak valid → 7
    /// (fail-safe); nilai ≤ 0 berarti reminder dinonaktifkan.
    /// </summary>
    Task<int> GetRenewalReminderDaysAsync(CancellationToken cancellationToken = default);

    /// <summary>TASK3-009 (ABUSE_RGIP): maksimal registrasi per IP per 24 jam. Tidak valid → 3.</summary>
    Task<int> GetAbuseRegistrationIpLimitAsync(CancellationToken cancellationToken = default);

    /// <summary>TASK3-009 (ABUSE_QTDT): maksimal pelanggaran kuota per user per hari. Tidak valid → 10.</summary>
    Task<int> GetAbuseQuotaHitsPerDayAsync(CancellationToken cancellationToken = default);

    /// <summary>TASK3-009 (ABUSE_RETAIN_D): retensi tb_log_activity dalam hari. Tidak valid → 90; ≤ 0 → cleanup dilewati.</summary>
    Task<int> GetActivityRetentionDaysAsync(CancellationToken cancellationToken = default);
}
