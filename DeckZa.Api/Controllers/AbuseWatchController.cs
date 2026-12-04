using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using DeckZa.Api.Authorization;
using DeckZa.Api.Helpers;
using DeckZa.Application.Common;
using DeckZa.Application.Interfaces.Queries;

namespace DeckZa.Api.Controllers;

[ApiController]
[Route("api/abuse-watch")]
[Authorize]
public class AbuseWatchController : ControllerBase
{
    private readonly IAbuseWatchQueryService _abuseWatchQueryService;

    public AbuseWatchController(IAbuseWatchQueryService abuseWatchQueryService) =>
        _abuseWatchQueryService = abuseWatchQueryService;

    /// <summary>TASK3-009 §2: ringkasan Abuse Watch (read-only, untuk ditinjau admin).</summary>
    [HttpGet("summary")]
    [RequireMenuAccess(PermissionAction.Load, "MNT-PAY-ABU")]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken)
    {
        var summary = await _abuseWatchQueryService.GetSummaryAsync(cancellationToken);
        return Ok(ApiResponseFactory.Success(summary, "Abuse watch summary retrieved successfully"));
    }
}
