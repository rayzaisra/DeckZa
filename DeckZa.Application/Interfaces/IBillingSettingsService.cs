namespace DeckZa.Application.Interfaces;

public interface IBillingSettingsService
{
    Task<string> GetBillingModeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Jumlah hari pengingat perpanjangan (BILL_RMDAY). Nilai tidak valid → 7
    /// (fail-safe); nilai ≤ 0 berarti reminder dinonaktifkan.
    /// </summary>
    Task<int> GetRenewalReminderDaysAsync(CancellationToken cancellationToken = default);
}
