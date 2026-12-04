namespace DeckZa.Application.Interfaces;

/// <summary>
/// TASK3-009 §0: retensi tb_log_activity — menghapus baris lebih tua dari
/// ABUSE_RETAIN_D hari (default 90) agar tabel tidak tumbuh tanpa batas.
/// Retensi wajib ≥ rentang filter maksimum Abuse Watch (30 hari).
/// </summary>
public interface IActivityRetentionService
{
    /// <summary>Menghapus baris tb_log_activity di luar retensi. Mengembalikan jumlah baris terhapus.</summary>
    Task<long> CleanupAsync(CancellationToken cancellationToken = default);
}
