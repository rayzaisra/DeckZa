using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using DeckZa.Api.Authorization;
using DeckZa.Api.Helpers;
using DeckZa.Application.Common;
using DeckZa.Application.DTOs.General;
using DeckZa.Application.Interfaces.Queries;

namespace DeckZa.Api.Controllers;

[ApiController]
[Route("api/audit/subscription")]
[Authorize]
public class UserAuditController : ControllerBase
{
    private readonly IUserAuditQueryService _auditQueryService;

    public UserAuditController(IUserAuditQueryService auditQueryService) => _auditQueryService = auditQueryService;

    /// <summary>TASK3-006: daftar perubahan entitlement (Subscription Audit), read-only.</summary>
    [HttpPost("list")]
    [RequireMenuAccess(PermissionAction.Load, "MNT-PAY-AUD")]
    public async Task<IActionResult> List(
        [FromBody] DataTableRequestDto request,
        [FromQuery] string? user,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] string? column,
        CancellationToken cancellationToken)
    {
        var result = await _auditQueryService.GetListAsync(request, user, dateFrom, dateTo, column, cancellationToken);
        return Ok(ApiResponseFactory.Page(result.Data, request, result.TotalCount, "Audit entries retrieved successfully."));
    }
}
