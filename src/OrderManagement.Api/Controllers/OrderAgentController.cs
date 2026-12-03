using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using OrderManagement.Api.Services.AI;

[ApiController]
[Route("api/agent")]
public class OrderAgentController : ControllerBase
{
    private readonly OrderAgentService _agentService;

    public OrderAgentController(OrderAgentService agentService)
    {
        _agentService = agentService;
    }

    public sealed record AgentChatRequest(string Message, string? SessionId);

    [HttpPost("chat")]
    public async Task<IActionResult> Chat(
        [FromBody] AgentChatRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest("Message 不能为空");

        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();
        var authorization = Request.Headers.Authorization.ToString();

        var result = await _agentService.ChatAsync(
            userId,
            request.SessionId,
            request.Message,
            authorization,
            cancellationToken);

        return Ok(new
        {
            sessionId = result.SessionId,
            answer = result.Answer
        });    }
    
    
}