using Microsoft.EntityFrameworkCore;

using DeckZa.Application.DTOs.Audit;
using DeckZa.Application.Interfaces;
using DeckZa.Infrastructure.Data;
using DeckZa.Application.Interfaces.Queries;
namespace DeckZa.Infrastructure.Queries;

/// <summary>
/// TASK3-009 §2: sumber data Abuse Watch — read-only, semua dari tb_log_activity,
/// um_user_audit_trail_detail, dan um_user_app. Deteksi, bukan pencegahan.
/// </summary>
public class AbuseWatchQueryService : IAbuseWatchQueryService
{
    private readonly DeckZaDbContext _context;
    private readonly AuditLogDbContext _activityContext;
    private readonly IBillingSettingsService _billingSettings;

    public AbuseWatchQueryService(
        DeckZaDbContext context,
        AuditLogDbContext activityContext,
        IBillingSettingsService billingSettings)
    {
        _context = context;
        _activityContext = activityContext;
        _billingSettings = billingSettings;
    }

    public async Task<AbuseWatchSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var registrationIpLimit = await _billingSettings.GetAbuseRegistrationIpLimitAsync(cancellationToken);
        var quotaHitsLimit = await _billingSettings.GetAbuseQuotaHitsPerDayAsync(cancellationToken);
        var now = DateTime.Now;
        var last24h = now.AddHours(-24);
        var last30d = now.AddDays(-30);

        var summary = new AbuseWatchSummaryDto();

        // ① Registrasi per IP dalam 24 jam > ABUSE_RGIP.
        summary.RegistrationsPerIp = await _activityContext.tb_log_activity
            .AsNoTracking()
            .Where(e => e.path != null
                        && e.path.Contains("/api/auth/register")
                        && e.created_date >= last24h)
            .GroupBy(e => e.ip_address)
            .Select(g => new AbuseWatchSummaryDto.RegistrationsPerIpItem
            {
                IpAddress = g.Key ?? string.Empty,
                Count = g.Count(),
            })
            .Where(x => x.Count > registrationIpLimit)
            .OrderByDescending(x => x.Count)
            .ToListAsync(cancellationToken);

        // ② User dengan pelanggaran kuota (4xx pada /api/task) > ABUSE_QTDT dalam 24 jam.
        summary.QuotaHitsPerUser = await _activityContext.tb_log_activity
            .AsNoTracking()
            .Where(e => e.user_id != null
                        && e.status_code >= 400
                        && e.status_code < 500
                        && e.path != null
                        && e.path.Contains("/api/task")
                        && e.created_date >= last24h)
            .GroupBy(e => e.user_id)
            .Select(g => new AbuseWatchSummaryDto.QuotaHitsPerUserItem
            {
                UserId = g.Key ?? string.Empty,
                Count = g.Count(),
            })
            .Where(x => x.Count > quotaHitsLimit)
            .OrderByDescending(x => x.Count)
            .ToListAsync(cancellationToken);

        // ③ User yang sering berganti plan (audit trail TASK3-006, 30 hari).
        summary.PlanSwitches = await _context.um_user_audit_trail_detail
            .AsNoTracking()
            .Where(d => d.column_name == "plan_id")
            .Join(_context.um_user_audit_trail.AsNoTracking(),
                d => d.um_user_audit_trail_id,
                t => t.id,
                (d, t) => new { d.um_user_audit_trail_id, TargetUserId = t.target_user_id, t.created_date })
            .Where(x => x.created_date >= last30d && x.TargetUserId != null)
            .GroupBy(x => x.TargetUserId)
            .Select(g => new AbuseWatchSummaryDto.PlanSwitchItem
            {
                TargetUserId = g.Key ?? string.Empty,
                Count = g.Count(),
            })
            .Where(x => x.Count > 1)
            .OrderByDescending(x => x.Count)
            .ToListAsync(cancellationToken);

        // ④ Satu domain email dengan banyak akun aktif (ambang = ABUSE_RGIP, K3).
        var domains = await _context.um_user_app
            .AsNoTracking()
            .Where(u => u.email != null && u.isDeleted != true)
            .Select(u => u.email!)
            .ToListAsync(cancellationToken);

        summary.EmailDomains = domains
            .Select(email =>
            {
                var at = email.IndexOf('@');
                return at > 0 && at < email.Length - 1 ? email[(at + 1)..].ToLowerInvariant() : string.Empty;
            })
            .Where(domain => domain != string.Empty)
            .GroupBy(domain => domain)
            .Select(g => new AbuseWatchSummaryDto.EmailDomainItem { Domain = g.Key, Count = g.Count() })
            .Where(x => x.Count >= registrationIpLimit)
            .OrderByDescending(x => x.Count)
            .ToList();

        summary.RegistrationIpLimit = registrationIpLimit;
        summary.QuotaHitsLimit = quotaHitsLimit;
        summary.ActivityRetentionDays = await _billingSettings.GetActivityRetentionDaysAsync(cancellationToken);

        return summary;
    }
}
