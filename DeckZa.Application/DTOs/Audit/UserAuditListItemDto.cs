namespace DeckZa.Application.DTOs.Audit;

/// <summary>TASK3-006: baris audit perubahan entitlement (header + detail yang sudah diflatkan).</summary>
public sealed class UserAuditListItemDto
{
    public DateTime? CreatedDate { get; set; }
    public string? Actor { get; set; }
    public string? TargetUserId { get; set; }
    public string ColumnName { get; set; } = string.Empty;
    public string? ValueBefore { get; set; }
    public string? Value { get; set; }
}
