using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderManagement.Api.Services.AI;

namespace OrderManagement.Api.Controllers;

[ApiController]
[Route("api/multi-agent")]
[Authorize]
public class MultiAgentController(
    MultiAgentService multiAgentService) : ControllerBase
{
    [HttpPost("chat")]
    public async Task<IActionResult> Chat(
        [FromBody] MultiAgentChatRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest("Message 不能为空。");
        }

        var result = await multiAgentService.ChatAsync(
            request.Message,
            cancellationToken);

        return Ok(new
        {
            message = request.Message,
            answer = result
        });
    }
}

public sealed record MultiAgentChatRequest(string Message);