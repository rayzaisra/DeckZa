using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using DeckZa.Api.Authorization;
using DeckZa.Api.Helpers;
using DeckZa.Application.Common;
using DeckZa.Application.DTOs.General;
using DeckZa.Application.DTOs.Tasks;
using DeckZa.Application.Interfaces;

namespace DeckZa.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[RequireMenuAccess(PermissionAction.Load, "TSK-KANBAN", "TSK-CAL")]
public class TaskController : ControllerBase
{
    private const string ExcelContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly ITaskService _taskService;
    private readonly ITaskImportService _taskImportService;
    private readonly IPlanService _planService;
    private readonly ICurrentUserService _currentUser;

    public TaskController(
        ITaskService taskService,
        ITaskImportService taskImportService,
        IPlanService planService,
        ICurrentUserService currentUser)
    {
        _taskService = taskService;
        _taskImportService = taskImportService;
        _planService = planService;
        _currentUser = currentUser;
    }

    [HttpPost("list")]
    public async Task<IActionResult> GetList([FromBody] TaskListRequestDto request)
    {
        var result = await _taskService.GetListAsync(request);
        return Ok(ApiResponseFactory.Page(result.Data, request, result.TotalCount, "Tasks retrieved successfully"));
    }

    [HttpPost("board")]
    public async Task<IActionResult> GetBoard([FromBody] TaskBoardRequestDto request)
        => Ok(ApiResponseFactory.Success(await _taskService.GetBoardAsync(request), "Task board retrieved successfully"));

    [HttpPost("calendar")]
    public async Task<IActionResult> GetCalendar([FromBody] TaskCalendarRequestDto request)
        => Ok(ApiResponseFactory.Success(await _taskService.GetCalendarAsync(request), "Task calendar retrieved successfully"));

    [HttpGet("{taskId:guid}")]
    public async Task<IActionResult> Get(Guid taskId)
    {
        var task = await _taskService.GetByIdAsync(taskId);
        return task == null
            ? NotFound(ApiResponseFactory.NotFound<TaskDetailDto>("Task not found."))
            : Ok(ApiResponseFactory.Success(task, "Task retrieved successfully"));
    }

    [HttpGet("{taskId:guid}/history")]
    public async Task<IActionResult> GetHistory(Guid taskId)
        => Ok(ApiResponseFactory.Success(await _taskService.GetHistoryAsync(taskId), "Task history retrieved successfully"));

    [HttpPost]
    [RequireMenuAccess(PermissionAction.AddEdit, "TSK-KANBAN", "TSK-CAL")]
    public async Task<IActionResult> Create([FromBody] TaskEditDto dto)
        => ToActionResult(await _taskService.CreateAsync(dto));

    [HttpPut("{taskId:guid}")]
    [RequireMenuAccess(PermissionAction.AddEdit, "TSK-KANBAN", "TSK-CAL")]
    public async Task<IActionResult> Update(Guid taskId, [FromBody] TaskEditDto dto)
        => ToActionResult(await _taskService.UpdateAsync(taskId, dto));

    [HttpPost("{taskId:guid}/move")]
    [RequireMenuAccess(PermissionAction.AddEdit, "TSK-KANBAN", "TSK-CAL")]
    public async Task<IActionResult> Move(Guid taskId, [FromBody] TaskStatusMoveDto dto)
        => ToActionResult(await _taskService.MoveAsync(taskId, dto));

    [HttpDelete("{taskId:guid}")]
    [RequireMenuAccess(PermissionAction.Delete, "TSK-KANBAN", "TSK-CAL")]
    public async Task<IActionResult> Delete(Guid taskId)
        => ToActionResult(await _taskService.DeleteAsync(taskId));

    [HttpGet("import-template")]
    [RequireMenuAccess(PermissionAction.Export, "TSK-KANBAN", "TSK-CAL")]
    public async Task<IActionResult> GetImportTemplate(CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId;
        if (!string.IsNullOrWhiteSpace(userId))
        {
            var plan = await _planService.GetEffectivePlanAsync(userId, cancellationToken);
            if (plan is { AllowsExcelImport: false })
            {
                return StatusCode(403, ApiResponseFactory.Error<string>(
                    "Excel import is not available on your plan."));
            }
        }

        var template = await _taskImportService.BuildTemplateAsync(cancellationToken);
        return File(template.Content, ExcelContentType, template.FileName);
    }

    [HttpPost("import")]
    [RequestSizeLimit(1048576)]
    [RequireMenuAccess(PermissionAction.Import, "TSK-KANBAN", "TSK-CAL")]
    public async Task<IActionResult> Import([FromForm] IFormFile? file, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId;
        if (!string.IsNullOrWhiteSpace(userId))
        {
            var plan = await _planService.GetEffectivePlanAsync(userId, cancellationToken);
            if (plan is { AllowsExcelImport: false })
            {
                return StatusCode(403, ApiResponseFactory.Error<TaskImportResultDto>(
                    "Excel import is not available on your plan."));
            }
        }

        if (file == null)
        {
            return BadRequest(ApiResponseFactory.Error<TaskImportResultDto>("Please choose an Excel file."));
        }

        var outcome = await _taskImportService.ImportAsync(
            file.OpenReadStream(),
            file.FileName,
            file.Length,
            cancellationToken);

        return outcome.Success
            ? Ok(ApiResponseFactory.Success(outcome.Result, outcome.Message))
            : outcome.IsForbidden
                ? StatusCode(403, ApiResponseFactory.Error<TaskImportResultDto>(outcome.Message))
                : BadRequest(ApiResponseFactory.Error<TaskImportResultDto>(outcome.Message));
    }

    private IActionResult ToActionResult(BaseGeneralResponse result)
    {
        var response = ApiResponseFactory.FromResult(result);
        return result.Success ? Ok(response) : BadRequest(response);
    }
}
