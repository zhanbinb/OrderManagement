using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelContextProtocol.Client;

namespace OrderManagement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/mcp-test")]
public class McpTestController(IConfiguration configuration) : ControllerBase
{
    [HttpGet("tools")]
    public async Task<IActionResult> GetTools(
        CancellationToken cancellationToken)
    {
        var endpoint = configuration["Mcp:Endpoint"]
                       ?? throw new InvalidOperationException(
                           "MCP Endpoint 未配置");

        // 把当前用户的 JWT 转发给 MCP Server
        var authorization = Request.Headers.Authorization.ToString();

        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(endpoint),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = new Dictionary<string, string>
                {
                    ["Authorization"] = authorization
                }
            });

        await using var client = await McpClient.CreateAsync(
            transport,
            cancellationToken: cancellationToken);

        var tools = await client.ListToolsAsync(
            cancellationToken: cancellationToken);

        return Ok(tools.Select(x => new
        {
            name = x.Name,
            description = x.Description
        }));
    }
}