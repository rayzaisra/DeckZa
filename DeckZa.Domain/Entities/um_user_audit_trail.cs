using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DeckZa.Domain.Entities;

public partial class um_user_audit_trail
{
    public Guid id { get; set; }

    public bool? type { get; set; }

    [StringLength(100)]
    public string? created_by { get; set; }

    /// <summary>USER yang hak aksesnya berubah (TASK3-006) - berbeda dari created_by (aktor).</summary>
    [StringLength(100)]
    public string? target_user_id { get; set; }
    public DateTime? created_date { get; set; }
}
