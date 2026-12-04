namespace DeckZa.Application.DTOs.Audit;

/// <summary>TASK3-009: ringkasan Abuse Watch (read-only, untuk ditinjau admin).</summary>
public sealed class AbuseWatchSummaryDto
{
    /// <summary>Registrasi per IP dalam 24 jam yang melebihi ABUSE_RGIP.</summary>
    public List<RegistrationsPerIpItem> RegistrationsPerIp { get; set; } = new();

    /// <summary>User dengan pelanggaran kuota (4xx pada /api/task) melebihi ABUSE_QTDT dalam 24 jam.</summary>
    public List<QuotaHitsPerUserItem> QuotaHitsPerUser { get; set; } = new();

    /// <summary>User yang sering berganti plan (audit trail plan_id, 30 hari).</summary>
    public List<PlanSwitchItem> PlanSwitches { get; set; } = new();

    /// <summary>Domain email dengan banyak akun aktif.</summary>
    public List<EmailDomainItem> EmailDomains { get; set; } = new();

    public sealed class RegistrationsPerIpItem
    {
        public string IpAddress { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public sealed class QuotaHitsPerUserItem
    {
        public string UserId { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public sealed class PlanSwitchItem
    {
        public string TargetUserId { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public sealed class EmailDomainItem
    {
        public string Domain { get; set; } = string.Empty;
        public int Count { get; set; }
    }
    public int RegistrationIpLimit { get; set; }
    public int QuotaHitsLimit { get; set; }
    public int ActivityRetentionDays { get; set; }
}
