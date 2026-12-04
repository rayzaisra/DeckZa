using DeckZa.Application.Interfaces;
using DeckZa.Domain.Entities;
using DeckZa.Infrastructure.Data;

namespace DeckZa.Infrastructure.Services;

/// <summary>
/// TASK3-006: menulis satu baris um_user_audit_trail (created_by = aktor,
/// target_user_id = pemilik hak akses) plus baris detail (column_name, value,
/// value_before). Self-saving (G3): dipanggil setelah commit alur bisnis;
/// kegagalan tulis hanya masuk tb_log dan tidak menggagalkan transaksi bisnis.
/// </summary>
public class EntitlementAuditLogger : IEntitlementAuditLogger
{
    private readonly DeckZaDbContext _context;
    private readonly IErrorLogService _errorLog;

    public EntitlementAuditLogger(DeckZaDbContext context, IErrorLogService errorLog)
    {
        _context = context;
        _errorLog = errorLog;
    }

    public async Task LogAsync(string actorId, string targetUserId, string columnName,
        string? valueBefore, string? value, CancellationToken ct = default)
    {
        try
        {
            // Audit harus bermakna: tidak menulis bila nilai tidak berubah.
            if (string.Equals(valueBefore, value, StringComparison.Ordinal))
            {
                return;
            }

            var now = DateTime.Now;
            var trail = new um_user_audit_trail
            {
                id = Guid.NewGuid(),
                created_by = string.IsNullOrWhiteSpace(actorId) ? "system" : actorId,
                created_date = now,
                target_user_id = targetUserId,
            };

            await _context.um_user_audit_trail.AddAsync(trail, ct);
            await _context.um_user_audit_trail_detail.AddAsync(new um_user_audit_trail_detail
            {
                um_user_audit_trail_id = trail.id,
                column_name = columnName,
                value = value,
                value_before = valueBefore,
            }, ct);

            await _context.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            await _errorLog.LogAsync("EntitlementAudit", "ERROR", ex);
        }
    }
}
