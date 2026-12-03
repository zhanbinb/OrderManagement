using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderManagement.Api.Services.AI;
using OrderManagement.Api.Services.AI.Store;

namespace OrderManagement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ai/agent/actions")]
public class AgentActionController(
    IAgentActionStore actionStore,
    OrderTools orderTools) : ControllerBase
{
    [HttpPost("{operationId}/confirm")]
    public async Task<IActionResult> Confirm(
        string operationId,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirst(
            System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var action = await actionStore.GetAsync(
            operationId, cancellationToken);

        if (action == null)
            return NotFound("操作不存在或已过期。");

        // 确认操作必须属于当前登录用户
        if (action.UserId != userId)
            return Forbid();

        if (action.ActionType != "CancelOrder")
            return BadRequest("不支持的操作类型。");

        // 执行取消申请
        var result = await orderTools.RequestCancelOrderAsync(
            action.OrderNumber);

        // 执行成功后清除待确认操作
        await actionStore.RemoveAsync(
            operationId, cancellationToken);

        return Ok(new
        {
            Message = "取消申请已提交",
            Result = result
        });
    }
}