namespace DeckZa.Application.DTOs.Plans;

public sealed class OwnedPlanDto
{
    public string PlanId { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public int OrderSeq { get; set; }
    public decimal PriceAmount { get; set; }
    public int StatusApproval { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public bool IsCurrent { get; set; }
}
