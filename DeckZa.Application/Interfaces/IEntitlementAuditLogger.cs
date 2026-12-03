namespace DeckZa.Application.Interfaces;

/// <summary>
/// TASK3-006: logger perubahan hak akses entitlement memakai ulang tabel
/// um_user_audit_trail + um_user_audit_trail_detail (sebelumnya belum pernah ditulis).
/// Tidak menulis apa-apa bila nilai tidak berubah.
/// </summary>
public interface IEntitlementAuditLogger
{
    Task LogAsync(string actorId, string targetUserId, string columnName,
        string? valueBefore, string? value, CancellationToken ct = default);
}
