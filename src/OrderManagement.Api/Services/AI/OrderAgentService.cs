
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using ModelContextProtocol.Client;
using OrderManagement.Api.Services.AI.Models;
using OrderManagement.Api.Services.AI.Store;

namespace OrderManagement.Api.Services.AI;

public sealed class OrderAgentService(
    IChatClient chatClient,
    IDistributedCache cache,
    IConfiguration configuration,
    ILoggerFactory loggerFactory,
    IAgentActionStore agentActionStore)
{
    public async Task<(string SessionId, string Answer)> ChatAsync(
        string userId,
        string? sessionId,
        string message,
        string authorization,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("用户 ID 不能为空", nameof(userId));

        if (string.IsNullOrWhiteSpace(authorization))
            throw new UnauthorizedAccessException("缺少用户认证信息");

        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("消息不能为空", nameof(message));

        // 1. 获取 MCP Server 地址
        var endpoint = configuration["Mcp:Endpoint"];

        if (string.IsNullOrWhiteSpace(endpoint))
            throw new InvalidOperationException("MCP Endpoint 未配置");

        // 2. 创建 MCP Client
        // 将当前用户的 JWT 转发给 MCP Server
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

        await using var mcpClient = await McpClient.CreateAsync(
            transport,
            cancellationToken: cancellationToken);

        // 3. 从 MCP Server 获取工具
        var mcpTools = await mcpClient.ListToolsAsync(
            cancellationToken: cancellationToken);

        var tools = mcpTools
            .Where(x=>x.Name!="RequestCancelOrderAsync")
            .Cast<AITool>()
            .ToList();

        // 4. 创建 Agent
        // Agent 使用远程 MCP 工具，不再直接依赖本地 OrderTools
        var agent = new ChatClientAgent(
            chatClient,
            instructions: """
                          你是一个订单管理系统的智能客服助手，必须使用简体中文回答。

                          你可以使用以下工具：

                          1. SearchKnowledgeAsync
                             查询订单业务规则、订单操作流程、业务说明等知识。
                             遇到业务规则问题时优先调用。

                          2. GetOrderStatusAsync
                             根据订单编号查询真实订单状态。

                          3. GetOrderDetailAsync
                             查询订单详细信息。

                          4. GetMyOrderCountAsync
                             查询当前登录用户的订单数量。

                          5. RequestCancelOrderAsync
                             为用户发起订单取消申请。

                          工具使用规则：

                          1. 涉及订单业务规则的问题，调用知识库工具，不要凭空编造规则。
                          2. 涉及具体订单状态的问题，调用订单查询工具。
                          3. 同时涉及业务规则和具体订单状态的问题，应根据需要调用两个工具，再综合结果回答。
                          4. 不要把知识库中的规则当作某个订单的真实状态。
                          5. 不要把工具没有返回的信息当作事实。
                          6. 如果工具没有找到相关信息，明确告诉用户。
                          7. 发起取消申请前，必须先向用户确认，不允许擅自发起。
                          8. 不得声称已经完成取消，除非工具明确返回成功。
                          """,
            name: "OrderAgent",
            description: "负责订单查询、订单详情和取消申请",
            tools: tools,
            loggerFactory: loggerFactory);

        // 5. 生成或恢复 SessionId
        sessionId ??= Guid.NewGuid().ToString("N");

        // 用户 ID + SessionId，隔离不同用户的会话
        var cacheKey = $"agent:session:{userId}:{sessionId}";

        AgentSession session;

        var json = await cache.GetStringAsync(
            cacheKey,
            cancellationToken);

        if (string.IsNullOrEmpty(json))
        {
            // 新建 Agent Session
            session = await agent.CreateSessionAsync(
                cancellationToken);
        }
        else
        {
            // 从 Redis 恢复 Agent Session
            using var document = JsonDocument.Parse(json);

            session = await agent.DeserializeSessionAsync(
                document.RootElement.Clone(),
                cancellationToken: cancellationToken);
        }

        // 6. 执行 Agent
        // Agent 根据用户问题自主选择 MCP 工具
        var response = await agent.RunAsync(
            message,
            session,
            cancellationToken: cancellationToken);

        // 7. 序列化 Session
        var sessionJson = await agent.SerializeSessionAsync(
            session,
            cancellationToken: cancellationToken);

        // 8. 保存到 Redis
        await cache.SetStringAsync(
            cacheKey,
            sessionJson.GetRawText(),
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow =
                    TimeSpan.FromDays(30)
            },
            cancellationToken);

        return (sessionId, response.Text);
    }
    
    public async Task<PendingAgentAction> CreateCancelConfirmationAsync(
        string userId,
        string sessionId,
        string orderNumber,
        CancellationToken cancellationToken = default)
    {
        var action = new PendingAgentAction(
            OperationId: Guid.NewGuid().ToString("N"),
            UserId: userId,
            SessionId: sessionId,
            OrderNumber: orderNumber,
            ActionType: "CancelOrder",
            CreatedAt: DateTime.UtcNow);

        await agentActionStore.SaveAsync(action, cancellationToken);

        return action;
    }}
