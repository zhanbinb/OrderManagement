# Function Calling、Agent 与 MCP、HITL 审批（阶段 39）

> 2026-12-01 ~ 12-03 主线：从 Function Calling（工具调用）到 AIAgent、MCP Server/Client 双向、再到 HITL 人工确认（订单取消审批 + 待确认操作存储）。
> 实验代码：`Services/AI/OrderTools.cs`、`OrderAgentService.cs`、`MCP/`、`Store/RedisAgentActionStore.cs`、`Controllers/{OrderAgent,McpTest,AgentAction,OrderApproval}Controller.cs`、`Entities/PendingOperation.cs`
> 配套：[RAG 实战](20-RAG知识库问答实战.md) · [多智能体与工作流](21-多智能体与工作流.md) · [18 .NET AI 实战](18-dotnet-ai实战.md)

---

## 一、Function Calling：OrderTools

```csharp
public sealed class OrderTools
{
    [Description("根据订单编号查询当前登录用户自己的订单状态。")]
    public async Task<string> GetOrderStatusAsync(
        [Description("需要查询的订单编号，例如 ORD20261102001")]
        string orderNo,
        CancellationToken ct = default) { ... }
}
```

**四个关键设计**（面试可深挖）：
1. **`[Description]` 是给模型看的** —— 类/方法/参数描述决定模型何时调用、怎么填参
2. **权限收口在工具内**：`ICurrentUser` 校验登录 + `OwnerUserId == userId` 防越权 —— **模型只描述意图，工具才决定能不能做**
3. **只给读工具**：查询/详情/数量；**取消等写操作不直给工具**（走 HITL 审批，见下）
4. `LastPendingOperationId` 暴露挂起操作 ID 给 Agent 链路（跨工具传递状态）

## 二、AIAgent（Microsoft.Agents.AI）

```csharp
var agent = chatClient.AsAIAgent(
    name: "OrderAgent",
    description: "负责查询当前登录用户的订单状态……",
    instructions: """你是订单领域专家……不允许执行订单取消、修改或删除操作。""",
    tools: [
        AIFunctionFactory.Create(orderTools.GetOrderStatusAsync),
        ...
    ],
    loggerFactory: loggerFactory);
```

- `chatClient.AsAIAgent(...)`：把 `IChatClient` + 工具 + 指令打包成 Agent（`Microsoft.Agents.AI 1.28.0`）
- **instructions 是行为边界**（"不猜测订单状态""不允许执行取消"）；工具是能力边界

## 三、MCP：Server + Client 双向 ⭐

**作为 Server（暴露工具）**：

```csharp
// Program.cs
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    .WithTools<OrderMcpTools>()
    .WithTools<RagMcpTools>();
app.MapMcp("/mcp").RequireAuthorization();    // 端点受 JWT 保护

// 工具声明
[McpServerToolType]
public class OrderMcpTools(ILogger<OrderMcpTools> logger)
{
    [McpServerTool]
    [Description("根据订单编号查询订单状态")]
    public async Task<string> GetOrderStatusAsync(string orderNumber, OrderTools orderTools) { ... }
}
```

**作为 Client（消费工具）**：

```csharp
var transport = new HttpClientTransport(new HttpClientTransportOptions
{
    Endpoint = new Uri(endpoint),                        // Mcp:Endpoint 配置
    TransportMode = HttpTransportMode.StreamableHttp,
    AdditionalHeaders = { ["Authorization"] = authorization }   // JWT 转发
});
await using var mcpClient = await McpClient.CreateAsync(transport, ct);
var mcpTools = await mcpClient.ListToolsAsync(ct);
```

**MCP 要点**：
- **StreamableHttp** 传输（可无状态）；`ModelContextProtocol 2.4.0`
- **认证链路**：客户端把用户 JWT 放 `AdditionalHeaders` 转发 → Server 端 `MapMcp().RequireAuthorization()` 校验 —— **工具按调用者权限执行**（OrderTools 内 `ICurrentUser` 再校验）
- **一个 API 同时是 Server 和 Client**：本项目 `/mcp` 暴露工具，同时 `OrderAgentService` 作 Client 拉工具
- 验证端点：`GET /api/mcp-test/tools`（列出 Server 可用工具）

## 四、HITL：订单取消审批 ⭐

**问题**：AI 能查询，但**取消订单是不可逆写操作** —— 不能让模型直接执行。

**方案：两阶段待确认操作（PendingOperation）**：

```
Agent 调 RequestCancelOrderAsync(orderNo)
  → 校验登录/越权/订单状态
  → 写 PendingOperation{OperationType:"CancelOrder", ResourceId, Status:Pending, ExpiresAt}
  → 返回 operationId 给用户："请确认取消"
用户 POST /api/orders/approval/{operationId}/confirm
  → 校验 Status==Pending 且未过期
  → 执行取消 + Status:Confirmed
  → 过期/非 Pending → 409 Conflict
```

| 字段 | 作用 |
| --- | --- |
| `OperationType` | 操作类型（CancelOrder…）可扩展 |
| `Status`（`PendingOperationStatus`） | Pending → Confirmed / Expired / Canceled 状态机 |
| `ExpiresAt` | **审批时效**（过期自动失效，防挂起请求长期有效） |
| `ResourceId` | 关联订单主键 |

- **RedisAgentActionStore**：Agent 会话中的待确认动作按 `agent:pending-action:{id}` + `agent:pending-session:{userId}:{sessionId}` 双键索引，**10 分钟过期**
- API：`POST /api/orders/approval/{operationId}/confirm`（`[Authorize]`，失败 409）

**设计原则（面试答法）**：
> 读操作直接给工具；**写/不可逆操作走「工具发起 → 用户确认 → 执行」三步**；确认必须校验发起者身份 + 操作时效 + 状态机防重放。

## 五、API 速查

| 端点 | 用途 |
| --- | --- |
| `POST /api/agent/chat` | Agent 对话（MCP Client 拉工具 + 多轮） |
| `GET /api/mcp-test/tools` | 列出 MCP Server 工具（验证双向） |
| `POST /api/orders/approval/{id}/confirm` | 确认执行挂起操作（HITL） |
| `/mcp`（MapMcp） | MCP Server 端点（JWT 保护） |

## 六、常见坑

1. **给 Agent 全量写工具** = 事故温床 —— 取消/删除必须 HITL 确认
2. `[Description]` 写不好 → 模型不调工具/填错参数（描述要含示例值）
3. 工具不做权限校验 → 越权（越权判断在工具内用 `ICurrentUser`，不信模型传的 userId）
4. MCP 工具链路忘转发 JWT → Server 端拿不到用户身份
5. 待确认操作不过期 → 旧请求被恶意确认；必须 `ExpiresAt` + 状态机
6. `Stateless = true` 的 MCP 传输没有会话保持 —— 状态自己存（本项目 RedisAgentActionStore）

## 七、面试速记卡

- 「Function Calling 的安全边界？」→ 工具描述给模型、权限校验在工具内；写操作 HITL
- 「MCP 是什么？」→ 工具协议标准化：Server 暴露 `[McpServerTool]`、Client `ListToolsAsync` 拉取；StreamableHttp 传输、可带认证头转发
- 「HITL 怎么设计？」→ PendingOperation 状态机 + 过期时间 + 确认接口二次校验身份与状态
- 「Agent 和普通 Chat 的区别？」→ Agent = ChatClient + instructions + 工具循环（自主决定调用）

## 相关链接

- 项目代码：`OrderManagement/src/OrderManagement.Api/Services/AI/{OrderTools,OrderAgentService,MCP,Store}/`
- MCP 协议：https://modelcontextprotocol.io/

---
#dotnet #function-calling #mcp #agent #hitl
