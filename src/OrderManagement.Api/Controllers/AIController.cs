using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using OrderManagement.Api.DTOs.AI;
using OrderManagement.Api.Services.AI;

namespace OrderManagement.Api.Controllers;

[ApiController]
[Route("api/ai")]
[Authorize(Policy = "OrderRead")]
public class AIController : ControllerBase
{
    private readonly AIChatService _chatService;

    public AIController(AIChatService chatService)
    {
        _chatService = chatService;
    }

    [HttpPost("chat")]
    public async Task<ActionResult<AIChatResponse>> ChatAsync(
        [FromBody] AIChatRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
        {
            return BadRequest("Question 不能为空");
        }

        var result = await _chatService.ChatAsync(
            request.ConversationId,
            request.Question,
            cancellationToken);

        return Ok(result);
    }
    
    
    [HttpPost("chat/stream")]
    public async Task ChatStreamAsync(
        [FromBody] AIChatRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        // 告诉客户端：这是 SSE 流式响应
        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";

        await foreach (var chunk in _chatService.ChatStreamAsync(
                           request.Question,
                           cancellationToken))
        {
            // SSE 格式：data: 内容 + 两个换行符
            //var data = System.Text.Json.JsonSerializer.Serialize(chunk);
            
            // 处理文本中的换行，符合 SSE 数据格式
            var data = chunk
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Replace("\n", "\ndata: ");

            await Response.WriteAsync(
                $"data: {data}\n\n",
                cancellationToken);

            // 立即将缓冲区内容发送给客户端
            await Response.Body.FlushAsync(cancellationToken);
        }
    }
}