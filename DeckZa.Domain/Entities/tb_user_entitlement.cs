using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DeckZa.Domain.Entities;

public partial class tb_user_entitlement : BaseEntity
{
    public long id { get; set; }

    [Column(TypeName = "varchar(100)")]
    [StringLength(100)]
    public string user_id { get; set; } = string.Empty;

    [Column(TypeName = "varchar(20)")]
    [StringLength(20)]
    public string plan_id { get; set; } = string.Empty;

    public long? payment_request_id { get; set; }

    [Column(TypeName = "varchar(20)")]
    [StringLength(20)]
    public string source { get; set; } = string.Empty;

    [Column(TypeName = "datetime2")]
    public DateTime starts_at { get; set; }

    [Column(TypeName = "datetime2")]
    public DateTime? expires_at { get; set; }

    public bool is_revoked { get; set; }

    [Column(TypeName = "varchar(100)")]
    [StringLength(100)]
    public string? revoked_by { get; set; }

    [Column(TypeName = "datetime2")]
    public DateTime? revoked_date { get; set; }

    [Column(TypeName = "varchar(500)")]
    [StringLength(500)]
    public string? revoke_reason { get; set; }

    /// <summary>Tanggal terakhir email pengingat perpanjangan dikirim (TASK3-005).</summary>
    [Column("reminder_sent_date")]
    public DateTime? reminder_sent_date { get; set; }
}
