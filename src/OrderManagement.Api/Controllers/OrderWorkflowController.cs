using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderManagement.Api.Services.AI.Workflows;

namespace OrderManagement.Api.Controllers;

[ApiController]
[Route("api/workflow")]
[Authorize]
public class OrderWorkflowController(
    OrderWorkflowService workflowService) : ControllerBase
{
    [HttpPost("order")]
    public async Task<IActionResult> Execute(
        [FromBody] OrderWorkflowRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest("Message 不能为空。");
        }

        var result = await workflowService.ExecuteAsync(
            request.Message,
            cancellationToken);

        return Ok(new
        {
            input = request.Message,
            result
        });
    }
}

public sealed record OrderWorkflowRequest(string Message);